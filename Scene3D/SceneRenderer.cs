using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Avalonia.OpenGL;
using static Avalonia.OpenGL.GlConsts;

namespace TutiEditor.Scene3D;

/// <summary>Desenha uma <see cref="SceneMesh"/> com OpenGL (desktop ou ES), com suavização de bordas quando disponível.</summary>
public unsafe class SceneRenderer
{
    private const int GlBlend = 0x0BE2, GlSrcAlpha = 0x0302, GlOneMinusSrcAlpha = 0x0303, GlOne = 1, GlLines = 1;
    private const int GlReadFramebuffer = 0x8CA8, GlDrawFramebuffer = 0x8CA9, GlRgba8 = 0x8058, GlDepth24 = 0x81A6;
    private const int GlNearest = 0x2600, GlLequal = 0x0203, Samples = 4;

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void BlendFuncSeparate(int srcRgb, int dstRgb, int srcAlpha, int dstAlpha);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void StorageMultisample(int target, int samples, int format, int width, int height);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void BlitFramebuffer(int sx0, int sy0, int sx1, int sy1, int dx0, int dy0, int dx1, int dy1, int mask, int filter);

    private const string VertexShader = """
        ATTRIBUTE vec3 a_position;
        ATTRIBUTE vec3 a_normal;
        ATTRIBUTE vec4 a_color;
        VARYING_OUT vec4 v_color;
        uniform mat4 u_matrix;
        void main() {
            gl_Position = u_matrix * vec4(a_position, 1.0);
            float light = 1.0;
            if (dot(a_normal, a_normal) > 0.25) {
                light = 0.75 + 0.28 * max(dot(a_normal, normalize(vec3(0.35, 0.85, 0.5))), 0.0)
                             + 0.12 * max(dot(a_normal, normalize(vec3(-0.8, 0.1, -0.2))), 0.0);
            } else {
                // Linhas de contorno: um pouco à frente das faces, para não piscarem
                gl_Position.z -= 0.00003 * gl_Position.w;
            }
            v_color = vec4(a_color.rgb * light, a_color.a);
        }
        """;

    private const string FragmentShader = """
        VARYING_IN vec4 v_color;
        void main() { FRAG_COLOR = v_color; }
        """;

    private int _program, _vertexShader, _fragmentShader, _buffer, _vertexArray, _matrix;
    private int _solidCount, _lineCount, _transparentCount;
    private BlendFuncSeparate? _blend;

    private StorageMultisample? _storage;
    private BlitFramebuffer? _blit;
    private bool _multisample;
    private int _msFramebuffer, _msColor, _msDepth, _msWidth, _msHeight;

    /// <summary>Prepara os recursos; devolve a mensagem de erro, ou null se deu certo.</summary>
    public string? Initialize(GlInterface gl, GlVersion version)
    {
        var es = version.Type == GlProfileType.OpenGLES;
        var modern = !es && (version.Major > 3 || version is { Major: 3, Minor: >= 2 });
        var header = es ? "#version 100\nprecision highp float;\n" : modern ? "#version 150\n" : "#version 120\n";
        header += modern
            ? "#define ATTRIBUTE in\n#define VARYING_OUT out\n#define VARYING_IN in\nout vec4 o_color;\n#define FRAG_COLOR o_color\n"
            : "#define ATTRIBUTE attribute\n#define VARYING_OUT varying\n#define VARYING_IN varying\n#define FRAG_COLOR gl_FragColor\n";
        // A saída do fragmento não existe no shader de vértices
        var vertexHeader = header.Replace("out vec4 o_color;\n", "");

        _vertexShader = gl.CreateShader(GL_VERTEX_SHADER);
        if (gl.CompileShaderAndGetError(_vertexShader, vertexHeader + VertexShader) is { Length: > 0 } e1) return e1;
        _fragmentShader = gl.CreateShader(GL_FRAGMENT_SHADER);
        if (gl.CompileShaderAndGetError(_fragmentShader, header + FragmentShader) is { Length: > 0 } e2) return e2;
        _program = gl.CreateProgram();
        gl.AttachShader(_program, _vertexShader);
        gl.AttachShader(_program, _fragmentShader);
        gl.BindAttribLocationString(_program, 0, "a_position");
        gl.BindAttribLocationString(_program, 1, "a_normal");
        gl.BindAttribLocationString(_program, 2, "a_color");
        if (gl.LinkProgramAndGetError(_program) is { Length: > 0 } e3) return e3;
        _matrix = gl.GetUniformLocationString(_program, "u_matrix");

        _buffer = gl.GenBuffer();
        if (gl.IsGenVertexArraysAvailable && gl.IsBindVertexArrayAvailable) _vertexArray = gl.GenVertexArray();

        _blend = Load<BlendFuncSeparate>(gl, "glBlendFuncSeparate");
        if (version.Major >= 3)
        {
            _storage = Load<StorageMultisample>(gl, "glRenderbufferStorageMultisample");
            _blit = Load<BlitFramebuffer>(gl, "glBlitFramebuffer");
            _multisample = _storage != null && _blit != null;
        }
        return null;
    }

    private static T? Load<T>(GlInterface gl, string name) where T : Delegate
    {
        var address = gl.GetProcAddress(name);
        return address == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(address);
    }

    public void Upload(GlInterface gl, SceneMesh mesh)
    {
        var data = new List<float>(mesh.Solid.Count + mesh.Lines.Count + mesh.Transparent.Count);
        data.AddRange(mesh.Solid);
        data.AddRange(mesh.Lines);
        data.AddRange(mesh.Transparent);
        _solidCount = mesh.Solid.Count / SceneMesh.FloatsPerVertex;
        _lineCount = mesh.Lines.Count / SceneMesh.FloatsPerVertex;
        _transparentCount = mesh.Transparent.Count / SceneMesh.FloatsPerVertex;

        gl.BindBuffer(GL_ARRAY_BUFFER, _buffer);
        fixed (float* p = CollectionsMarshal.AsSpan(data))
            gl.BufferData(GL_ARRAY_BUFFER, data.Count * sizeof(float), (IntPtr)p, GL_STATIC_DRAW);
    }

    public void Render(GlInterface gl, int framebuffer, int width, int height, Matrix4x4 matrix)
    {
        while (gl.GetError() != 0) { }

        if (_multisample && PrepareMultisample(gl, width, height))
        {
            Draw(gl, width, height, matrix);
            gl.BindFramebuffer(GlReadFramebuffer, _msFramebuffer);
            gl.BindFramebuffer(GlDrawFramebuffer, framebuffer);
            _blit!(0, 0, width, height, 0, 0, width, height, GL_COLOR_BUFFER_BIT, GlNearest);
            gl.BindFramebuffer(GL_FRAMEBUFFER, framebuffer);
            if (gl.GetError() == 0) return;
        }

        // Sem suavização (placa ou driver não aceitam): desenha direto
        _multisample = false;
        gl.BindFramebuffer(GL_FRAMEBUFFER, framebuffer);
        Draw(gl, width, height, matrix);
    }

    private bool PrepareMultisample(GlInterface gl, int width, int height)
    {
        if (_msFramebuffer == 0)
        {
            _msFramebuffer = gl.GenFramebuffer();
            _msColor = gl.GenRenderbuffer();
            _msDepth = gl.GenRenderbuffer();
        }
        gl.BindFramebuffer(GL_FRAMEBUFFER, _msFramebuffer);
        if (_msWidth == width && _msHeight == height) return true;

        (_msWidth, _msHeight) = (width, height);
        gl.BindRenderbuffer(GL_RENDERBUFFER, _msColor);
        _storage!(GL_RENDERBUFFER, Samples, GlRgba8, width, height);
        gl.FramebufferRenderbuffer(GL_FRAMEBUFFER, GL_COLOR_ATTACHMENT0, GL_RENDERBUFFER, _msColor);
        gl.BindRenderbuffer(GL_RENDERBUFFER, _msDepth);
        _storage(GL_RENDERBUFFER, Samples, GlDepth24, width, height);
        gl.FramebufferRenderbuffer(GL_FRAMEBUFFER, GL_DEPTH_ATTACHMENT, GL_RENDERBUFFER, _msDepth);
        return gl.CheckFramebufferStatus(GL_FRAMEBUFFER) == GL_FRAMEBUFFER_COMPLETE;
    }

    private void Draw(GlInterface gl, int width, int height, Matrix4x4 matrix)
    {
        gl.Viewport(0, 0, width, height);
        gl.Enable(GL_DEPTH_TEST);
        gl.DepthFunc(GlLequal);
        gl.DepthMask(1);
        gl.ClearColor(0.90f, 0.93f, 0.95f, 1);
        gl.Clear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);

        gl.UseProgram(_program);
        // Matrizes do System.Numerics (vetor-linha) já estão na ordem que o OpenGL espera
        gl.UniformMatrix4fv(_matrix, 1, false, &matrix);

        if (_vertexArray != 0) gl.BindVertexArray(_vertexArray);
        gl.BindBuffer(GL_ARRAY_BUFFER, _buffer);
        const int stride = SceneMesh.FloatsPerVertex * sizeof(float);
        gl.VertexAttribPointer(0, 3, GL_FLOAT, 0, stride, IntPtr.Zero);
        gl.VertexAttribPointer(1, 3, GL_FLOAT, 0, stride, 3 * sizeof(float));
        gl.VertexAttribPointer(2, 4, GL_FLOAT, 0, stride, 6 * sizeof(float));
        for (var i = 0; i < 3; i++) gl.EnableVertexAttribArray(i);

        gl.DrawArrays(GL_TRIANGLES, 0, _solidCount);
        gl.DrawArrays(GlLines, _solidCount, _lineCount);

        // Vidros por último, sem esconder uns aos outros. O alfa da tela fica em 1, senão a janela apareceria através dela
        if (_transparentCount > 0 && _blend != null)
        {
            gl.Enable(GlBlend);
            _blend(GlSrcAlpha, GlOneMinusSrcAlpha, GlOne, GlOneMinusSrcAlpha);
            gl.DepthMask(0);
            gl.DrawArrays(GL_TRIANGLES, _solidCount + _lineCount, _transparentCount);
            gl.DepthMask(1);
            gl.Disable(GlBlend);
        }

        if (_vertexArray != 0) gl.BindVertexArray(0);
        gl.BindBuffer(GL_ARRAY_BUFFER, 0);
        gl.UseProgram(0);
    }

    public void Dispose(GlInterface gl)
    {
        gl.DeleteBuffer(_buffer);
        if (_vertexArray != 0) gl.DeleteVertexArray(_vertexArray);
        if (_msFramebuffer != 0)
        {
            gl.DeleteFramebuffer(_msFramebuffer);
            gl.DeleteRenderbuffer(_msColor);
            gl.DeleteRenderbuffer(_msDepth);
        }
        gl.DeleteProgram(_program);
        gl.DeleteShader(_vertexShader);
        gl.DeleteShader(_fragmentShader);
    }
}
