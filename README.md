# Passless

Software para Windows que bloqueia a execução de aplicativos específicos usando um PIN numérico.

Roda em segundo plano (ícone na bandeja), monitora processos do usuário e encerra executáveis cadastrados até que o PIN correto seja informado. Após o PIN, o app fica liberado **somente enquanto estiver aberto**; ao fechar ou reiniciar o PC, a próxima abertura pede o PIN de novo.

## Download

Baixe o executável pronto na página de **[Releases](https://github.com/The-P-P/passless/releases)** (arquivo `Passless.exe`, self-contained — não precisa instalar o .NET).

Novas versões: ao publicar uma tag `v*` (ex.: `v1.0.1`), o GitHub Actions gera o Release automaticamente.

## Abordagem técnica

| Escolha | Motivo |
| --- | --- |
| **C# / .NET 8 + WPF** | UI nativa, APIs de processo/registro e publicação em um único `.exe` |
| **App de bandeja (não serviço)** | Serviço Windows roda na Session 0 e dificulta mostrar a janela de PIN; a bandeja no logon do usuário é o encaixe certo |
| **Monitoramento + Kill** | Funciona sem privilégio de administrador e casa com bloqueio por nome (`chrome.exe`, `discord.exe`, etc.) |
| **PBKDF2-SHA256** | PIN nunca em texto puro: salt aleatório + hash com 200 000 iterações e comparação em tempo constante |

Não usamos driver/minifilter nem AppLocker: seriam mais rígidos, mas exigem assinatura, admin e complexidade desproporcional para o escopo de “usuário logado”.

## Arquitetura

```
Passless/
├── Passless.sln
└── src/Passless/
    ├── App.xaml(.cs)           # Instância única, bandeja, orquestração
    ├── Models/                 # AppConfig, BlockedAppInfo
    ├── Security/PinHasher.cs   # PBKDF2
    ├── Storage/ConfigStore.cs  # %AppData%\Passless\config.json
    ├── Services/
    │   ├── ProcessMonitor.cs   # Varredura ~250 ms
    │   ├── UnlockService.cs    # Unlock por sessão (enquanto o app está aberto)
    │   ├── StartupService.cs   # HKCU\...\Run
    │   └── TrayIconService.cs  # NotifyIcon
    └── Views/                  # Setup, Settings, Unlock
```

**Fluxo de bloqueio**

1. Detecta processo cujo nome está na lista e **não** está no período de unlock.
2. Captura o caminho (`MainModule.FileName` quando possível) e encerra o processo.
3. Abre a janela de PIN (uma por executável).
4. PIN correto → libera só nesta sessão (enquanto o processo estiver aberto) e relança o app.
5. PIN incorreto / cancelar → mantém o bloqueio.
6. Ao fechar o app (ou reiniciar o PC), a próxima abertura pede o PIN novamente.

## Pré-requisitos

- Windows 10/11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (para compilar)
- Runtime não é necessário se publicar com `--self-contained true`

## Compilar e executar

Na raiz do repositório:

```powershell
dotnet restore Passless.sln
dotnet run --project src/Passless/Passless.csproj
```

Build Release:

```powershell
dotnet build Passless.sln -c Release
```

### Publicar um `.exe` único

```powershell
dotnet publish src/Passless/Passless.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

Saída:

`src/Passless/bin/Release/net8.0-windows/win-x64/publish/Passless.exe`

## Uso

1. Execute o Passless. Na primeira vez, cadastre um PIN (4 a 8 dígitos).
2. Clique duas vezes no ícone da bandeja (ou use o menu) para abrir **Configurações**.
3. Adicione apps pelo nome (`notepad.exe`) ou por **Procurar...**.
4. Marque **Iniciar automaticamente com o Windows** se desejar.
5. Ao abrir um app bloqueado, o Passless encerra o processo e pede o PIN.
6. Com o PIN correto, o app abre e fica liberado só enquanto estiver em execução.

Configuração salva em:

`%AppData%\Passless\config.json`

O arquivo contém apenas `pinSaltBase64` / `pinHashBase64` — nunca o PIN em claro.

## Limitações

- O app bloqueado pode **piscar** um instante antes de ser encerrado (monitoramento por polling).
- Processos **elevados (admin)** podem não ser encerráveis pelo Passless em modo usuário.
- Encerrar o Passless no Gerenciador de Tarefas desliga a proteção.
- Renomear o `.exe` contorna o bloqueio por nome.
- Não é proteção parental/enterprise de nível kernel; é uma ferramenta prática de bloqueio para o usuário atual.

## Licença

Uso livre para fins pessoais e educacionais.
