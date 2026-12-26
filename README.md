# TutiEditor

Editor de planta baixa para desktop, feito para desenhar de forma simples a primeira visão de uma casa: cômodos, paredes, portas, janelas e móveis, com medidas reais.

## Sobre o nome

"Tuti" era o apelido do meu pai, já falecido. Ele não era engenheiro formado, mas era mestre em projetar e construir casas. Sabia dar a medida certa de um cômodo, onde abrir uma porta e por onde entra a luz. O TutiEditor leva o nome dele como homenagem.

## Objetivo

Criei o projeto, com a ajuda do Claude (IA da Anthropic), para montar uma visão inicial da casa que pretendo construir. Com ele dá para experimentar layouts e testar dimensões antes de levar a ideia a um profissional.

O TutiEditor **não substitui** um projeto arquitetônico ou de engenharia. Serve para estudar e conversar sobre a casa.

## Funcionalidades

- **Áreas (cômodos)** em formato retangular, em L, com canto chanfrado ou triangular, com edição de vértices (dividir e remover lados)
- **Tipos de piso** por área: madeira, cerâmica, porcelanato, cimentado, intertravado ou grama, com textura na planta e no PDF
- **Paredes** com espessura padrão do projeto ou própria para cada lado
- **Portas, janelas e vãos** posicionados nos lados das áreas, com sentido de abertura e lado da dobradiça
- **Portas de correr** de uma folha, de duas folhas que abrem um lado por vez ou de duas folhas que abrem do centro para os lados
- **Portões de veículos** deslizantes, basculantes, de abrir (2 folhas) ou de enrolar, com o espaço ocupado quando abertos
- **Móveis** de um catálogo, que podem ser girados, duplicados e reordenados
- **Cotas, grade, encaixe na grade (5 cm) e magnetismo** para alinhar com paredes e outros objetos
- **Quadro de esquadrias**, com a lista das portas, portões e janelas do projeto
- **Visão 3D** da casa sem telhado, que acompanha as alterações da planta (menu Exibir)
- **Exportação para PDF** para impressão
- **Desfazer e refazer**, com limite de passos configurável por projeto (padrão: 30)
- **Salvamento automático** em intervalo configurável, com opção de recuperação

Os projetos são salvos em arquivos `.json`. Há um exemplo em [Samples/casa-exemplo.json](Samples/casa-exemplo.json).

## Como rodar

### Pré-requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- Windows, Linux ou macOS (a interface usa [Avalonia UI](https://avaloniaui.net/))

### Executar

Na pasta do projeto:

```bash
dotnet run
```

### Gerar um executável

```bash
# Linux
dotnet publish -c Release -r linux-x64 --self-contained

# Windows
dotnet publish -c Release -r win-x64 --self-contained
```

O executável fica em `bin/Release/net10.0/<runtime>/publish/`.

## Atalhos

| Ação | Atalho |
|---|---|
| Novo projeto | Ctrl+N |
| Abrir | Ctrl+O |
| Salvar / Salvar como | Ctrl+S / Ctrl+Shift+S |
| Exportar PDF | Ctrl+P |
| Desfazer / refazer | Ctrl+Z / Ctrl+Y (ou Ctrl+Shift+Z) |
| Duplicar seleção | Ctrl+D |
| Girar objeto 90° | R |
| Ligar/desligar magnetismo | M |
| Excluir seleção | Delete |
| Para cima / para baixo | PageUp / PageDown |
| Trazer para o topo / enviar para o fundo | Ctrl+PageUp / Ctrl+PageDown |

## Estrutura do código

| Pasta | Conteúdo |
|---|---|
| `Models/` | Planta, áreas, paredes, portas, portões, janelas, vãos e móveis |
| `ViewModels/` | Lógica da tela principal (MVVM com CommunityToolkit.Mvvm) |
| `Views/` | Janelas em XAML (principal, novo projeto, quadro de esquadrias, exportar PDF) |
| `Controls/` | Canvas de desenho da planta e renderização dos móveis |
| `Scene3D/` | Visão 3D: montagem da cena, volumes dos móveis e desenho em OpenGL |
| `Services/` | Salvar/abrir arquivos, diálogos, exportação de PDF e quadro de esquadrias |
| `Samples/` | Projeto de exemplo |

## Tecnologias

- C# / .NET 10
- Avalonia UI 11 (tema Fluent)
- CommunityToolkit.Mvvm
