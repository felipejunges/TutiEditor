using System;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using Avalonia.Rendering;
using TutiEditor.Models;

namespace TutiEditor.Scene3D;

/// <summary>Visão 3D da planta. Botão esquerdo gira, direito (ou do meio) move, roda aproxima.</summary>
public class View3DControl : OpenGlControlBase, ICustomHitTest
{
    public static readonly StyledProperty<FloorPlan?> PlanProperty = AvaloniaProperty.Register<View3DControl, FloorPlan?>(nameof(Plan));
    public static readonly StyledProperty<bool> ShowFurnitureProperty = AvaloniaProperty.Register<View3DControl, bool>(nameof(ShowFurniture), true);

    public FloorPlan? Plan { get => GetValue(PlanProperty); set => SetValue(PlanProperty, value); }
    public bool ShowFurniture { get => GetValue(ShowFurnitureProperty); set => SetValue(ShowFurnitureProperty, value); }

    /// <summary>O OpenGL começou a funcionar (false até o primeiro quadro).</summary>
    public bool IsReady { get; private set; }

    /// <summary>Erro ao preparar o desenho.</summary>
    public event Action<string>? Failed;

    private const float FieldOfView = MathF.PI / 4;
    private const float MinPitch = 0.05f, MaxPitch = MathF.PI / 2 - 0.001f;

    private SceneRenderer? _renderer;
    private bool _meshDirty = true;
    private bool _attached;

    // Câmera em órbita do alvo
    private Vector3 _target;
    private float _yaw, _pitch, _distance = 20;
    private bool _needsFit = true;
    private Point _last;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PlanProperty)
        {
            if (_attached && change.OldValue is FloorPlan old) old.Changed -= OnPlanChanged;
            if (_attached && change.NewValue is FloorPlan plan) plan.Changed += OnPlanChanged;
            _needsFit = true;
            Rebuild();
        }
        else if (change.Property == ShowFurnitureProperty) Rebuild();
        else if (change.Property == BoundsProperty) RequestNextFrameRendering();
    }

    // Só acompanha a planta enquanto está na tela: ela vive mais que a janela
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        if (Plan is { } plan) plan.Changed += OnPlanChanged;
        Rebuild();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        if (Plan is { } plan) plan.Changed -= OnPlanChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnPlanChanged(object? sender, PlanChangedEventArgs e) => Rebuild();

    private void Rebuild()
    {
        _meshDirty = true;
        RequestNextFrameRendering();
    }

    #region Câmera

    /// <summary>Vista inclinada, a partir da frente do terreno.</summary>
    public void ShowPerspective() => Fit(0.45f, 0.95f);

    public void ShowTop() => Fit(0, MaxPitch);

    private void Fit(float yaw, float pitch)
    {
        if (Plan is not { } plan) return;
        (_yaw, _pitch) = (yaw, pitch);
        _target = new Vector3((float)plan.LandWidth / 2, 0, (float)plan.LandDepth / 2);
        var radius = MathF.Sqrt((float)(plan.LandWidth * plan.LandWidth + plan.LandDepth * plan.LandDepth)) / 2;
        var aspect = Bounds.Height > 0 ? (float)(Bounds.Width / Bounds.Height) : 1;
        _distance = 1.08f * radius / MathF.Sin(FieldOfView / 2) / MathF.Min(1, aspect);
        RequestNextFrameRendering();
    }

    /// <summary>Do alvo para a câmera. Com yaw 0, a câmera fica na frente do terreno (Y maior na planta).</summary>
    private Vector3 Direction => new(MathF.Sin(_yaw) * MathF.Cos(_pitch), MathF.Sin(_pitch), MathF.Cos(_yaw) * MathF.Cos(_pitch));

    private Matrix4x4 ViewProjection(float aspect)
    {
        // "Para cima" acompanha o giro: funciona também na vista de cima, em que o eixo Y não serve
        var up = new Vector3(-MathF.Sin(_yaw) * MathF.Sin(_pitch), MathF.Cos(_pitch), -MathF.Cos(_yaw) * MathF.Sin(_pitch));
        var view = Matrix4x4.CreateLookAt(_target + Direction * _distance, _target, up);
        var near = MathF.Max(0.05f, _distance * 0.03f);
        return view * Matrix4x4.CreatePerspectiveFieldOfView(FieldOfView, aspect, near, _distance * 4 + 200);
    }

    public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        _last = e.GetPosition(this);
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = e.GetCurrentPoint(this);
        var delta = point.Position - _last;
        _last = point.Position;
        var (dx, dy) = ((float)delta.X, (float)delta.Y);

        if (point.Properties.IsRightButtonPressed || point.Properties.IsMiddleButtonPressed)
        {
            // O ponto sob o cursor acompanha o mouse, no plano do chão
            var unit = 2 * _distance * MathF.Tan(FieldOfView / 2) / MathF.Max(1, (float)Bounds.Height);
            var right = new Vector3(MathF.Cos(_yaw), 0, -MathF.Sin(_yaw));
            var forward = new Vector3(-MathF.Sin(_yaw), 0, -MathF.Cos(_yaw));
            _target += (-right * dx + forward * dy / MathF.Max(0.3f, MathF.Sin(_pitch))) * unit;
        }
        else if (point.Properties.IsLeftButtonPressed)
        {
            _yaw -= dx * 0.008f;
            _pitch = Math.Clamp(_pitch + dy * 0.008f, MinPitch, MaxPitch);
        }
        else return;
        RequestNextFrameRendering();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        _distance = Math.Clamp(_distance * MathF.Pow(0.88f, (float)e.Delta.Y), 1, 1000);
        e.Handled = true;
        RequestNextFrameRendering();
    }

    #endregion

    #region OpenGL

    protected override void OnOpenGlInit(GlInterface gl)
    {
        var renderer = new SceneRenderer();
        if (renderer.Initialize(gl, GlVersion) is { } error)
        {
            Failed?.Invoke(error);
            return;
        }
        _renderer = renderer;
        _meshDirty = true;
    }

    protected override void OnOpenGlDeinit(GlInterface gl)
    {
        _renderer?.Dispose(gl);
        _renderer = null;
    }

    protected override void OnOpenGlLost()
    {
        // O contexto se foi com os recursos dele: não há o que liberar
        _renderer = null;
        base.OnOpenGlLost();
    }

    protected override void OnOpenGlRender(GlInterface gl, int fb)
    {
        if (_renderer == null) return;
        var scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var width = Math.Max(1, (int)(Bounds.Width * scaling));
        var height = Math.Max(1, (int)(Bounds.Height * scaling));

        if (_needsFit && Plan != null)
        {
            _needsFit = false;
            ShowPerspective();
        }
        if (_meshDirty)
        {
            _meshDirty = false;
            _renderer.Upload(gl, Plan is { } plan ? SceneBuilder.Build(plan, ShowFurniture) : new SceneMesh());
        }
        _renderer.Render(gl, fb, width, height, ViewProjection((float)width / height));
        IsReady = true;
    }

    #endregion
}
