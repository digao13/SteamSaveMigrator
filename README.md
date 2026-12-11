# 🎮 SteamSaveMigrator

<div align="center">

<img src="src/SteamSaveMigrator.Wpf/Assets/app_icon.png" alt="SteamSaveMigrator Logo" width="128" height="128" />

### Utilitário Moderno em C# (.NET / WPF) para Detecção, Backup em Lote, Conquistas e Restauração Automática Transparente de Saves da Steam entre Perfis do Windows

[![.NET Version](https://img.shields.io/badge/.NET-8.0%20%7C%209.0%20%7C%2011.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Plataforma](https://img.shields.io/badge/Plataforma-Windows%2010%20%2F%2011-0078D6?logo=windows&logoColor=white)](https://www.microsoft.com/windows)
[![WPF Modern Dark](https://img.shields.io/badge/UI-WPF%20Dark%20Theme-38BDF8)](https://github.com/)
[![Licença MIT](https://img.shields.io/badge/Licen%C3%A7a-MIT-22C55E.svg)](LICENSE)
[![Segurança](https://img.shields.io/badge/Seguran%C3%A7a-Clean%20%26%20Zero%20Leaks-22C55E?logo=securityscorecard&logoColor=white)](SECURITY.md)
[![PRs Bem-vindos](https://img.shields.io/badge/PRs-Bem--vindos-brightgreen.svg)](CONTRIBUTING.md)

</div>

---

## 📖 Visão Geral

O **SteamSaveMigrator** resolve um dos problemas mais comuns enfrentados por jogadores de PC: **transferir saves de jogos entre diferentes usuários do Windows, formatar o sistema, trocar de computador ou migrar contas da Steam sem perder progresso e conquistas**.

Muitos jogos armazenam saves e dados em locais dispersos do sistema (`%USERPROFILE%`, `%APPDATA%`, `%LOCALAPPDATA%`, `%SAVEDGAMES%`, Documentos e nas pastas de `userdata` da Valve). Ao trocar de perfil do Windows ou de máquina, os caminhos absolutos ficam corrompidos ou inacessíveis.

Com o **SteamSaveMigrator**, você faz backup de múltiplos jogos com apenas **1 clique** e restaura tudo de forma **100% automatizada**, onde o motor inteligente converte e adapta os caminhos entre perfis de origem e destino sem necessidade de intervenção manual.

---

## ✨ Novidades da Versão v1.9.3

- **📐 Uniformização Visual das Tabelas e Seleção de Linhas**:
  - Corrigido o estilo global `DataGridCell` e `DataGridRow` (`App.xaml`), ajustando `VerticalAlignment="Stretch"` nas células (`MinHeight="42"`, `Padding="12,6"`) e vinculando `BorderBrush`, `BorderThickness` e `VerticalContentAlignment` no `ControlTemplate`, eliminando os degraus visuais ao selecionar uma linha.
  - Padronizados os badges da coluna **Correção** (`MinWidth="78"`, `MaxWidth="112"`, texto centralizado) e o alinhamento vertical dos botões na coluna **Ações**.

## ✨ Novidades da Versão v1.9.2

- **🏷️ Padronização da Fonte `UplayEmu` na Tabela Non-Steam**:
  - Renomeada a fonte exibida na coluna **Correção** de `ARTIFACT / UplayEmu` para `UplayEmu` (mantendo a detecção de `Goldberg UplayEmu Saves` e `uplay_emu`), evitando quebra ou alargamento indesejado na linha da tabela.
- **📋 Exibição Detalhada das Correções na Atualização**:
  - A aba **Configurações → Atualizações** agora exibe o changelog completo das correções e novidades da release do GitHub, com fallback direto para `RELEASE_NOTES_vX.Y.Z.md` no repositório.

## ✨ Novidades da Versão v1.9.0

- **🛡️ Nova Aba "Dados da Steam" (Backup Manual para Formatação / Instalação Limpa)**:
  - Permite inspecionar e fazer backup manual dos dados sensíveis da instalação da Steam antes de formatar o PC ou reinstalar o Windows:
    - **`userdata`** (Recomendado): Saves locais/Auto-Cloud, capturas de tela, configurações de controle e atalhos não-Steam.
    - **`config`** (Recomendado): Contas salvas (`loginusers.vdf`), bibliotecas (`libraryfolders.vdf`) e configurações globais (`config.vdf`).
    - **`steamapps\appmanifest_*.acf`** (Opcional): Manifestos para que a Steam reconheça imediatamente jogos em outros discos após a formatação.
    - **Personalizações** (Opcional): Pastas `skins`, `controller_base` e arquivo `steam.cfg`.
  - Restauração segura diretamente de um backup listado ou de um arquivo `.zip` externo, com aviso caso a Steam esteja aberta e opção de criar backup de segurança pré-restauração.
- **🎮 Detecção Aprimorada de Saves ARTIFACT / Goldberg UplayEmu (ex.: Rayman Legends Retold)**:
  - Adicionado suporte às pastas `Goldberg UplayEmu Saves`, `uplay_emu` e `Orbit` (em Roaming, Local, Documentos Públicos e ProgramData).
  - Novo catálogo interno de IDs Uplay/Ubisoft (`UplayAppNameCache`) garantindo identificação correta de jogos como *Rayman Legends Retold* (`5782` / `5731`) sem colisão com AppIDs da Steam.

## ✨ Novidades da Versão v1.8.4

- **🛡️ Validação de Integridade SHA-256 & Escrita Atômica na Restauração**:
  - `RestoreService` agora extrai cada arquivo para um temporário (`.ssm_tmp`), valida o hash **SHA-256** contra o `manifest.json` e só substitui o save original se a integridade estiver 100% íntegra — evitando corrupção silenciosa.
  - Erros de I/O em `TryMirrorFile` e `SyncRemoteCacheVdfAsync` agora são registrados via `Trace.WriteLine` em vez de silenciados.
- **⚡ Rollback da Nuvem sem Download Duplicado + Limpeza Automática**:
  - Ao confirmar a restauração de um save mais antigo/menor da nuvem, o app reutiliza o `.zip` já baixado (sem baixar 2x do Google Drive) e remove o arquivo temporário automaticamente ao concluir.
- **✅ Código 100% Limpo (0 Warnings)**:
  - Corrigidos todos os 6 avisos de compilação (`CS8604`, `CS8602` e `CA1416` na CLI) e atualizadas as referências de caminho no `build-release.ps1`.

## ✨ Novidades da Versão v1.8.3

- **🧹 Filtro Inteligente de Limpeza nos Backups (Saves Mais Leves e Consistentes)**:
  - O detector de saves (`SaveLocationDetector.IsJunkOrCacheFile`) agora ignora automaticamente arquivos e pastas de diagnóstico/cache que inchavam os `.zip` sem necessidade:
    - **Extensões ignoradas:** `.log`, `.dmp`, `.mdmp`, `.hdmp`, `.tmp`, `.etl`, `.crash`, `.upipelinecache`, `.ushaderprecache`, `.dxvk-cache`.
    - **Pastas ignoradas:** `Logs`, `Crashes`, `*Crashes` (ex.: `PBZCrashes`), `CrashReportClient`, `CrashDumps`, `WebCache`, `ShaderCache`, `D3DSCache`, `PipelineCaches`, `GPUCache`, `Code Cache` e `Telemetry`.
  - Mantém **100% dos arquivos de save reais** (`.sav`, `.sl2`, `.dat`, `.bin`, `.json`, `.ini`, etc.), reduzindo drasticamente o tamanho dos backups (ex.: de ~100 MB para poucos MB em jogos Unreal Engine) e acelerando o envio/download no Google Drive.

## ✨ Novidades da Versão v1.8.2

- **⏪ Rollback Seguro de Saves Mais Antigos / Menores (Nuvem e Local)**:
  - Quando o save atual no PC for maior em bytes do que o backup selecionado (por exemplo, ao voltar para um backup mais antigo ou trocar de um save de outro perfil para o seu), o aplicativo agora exibe uma **confirmação explícita** perguntando se você deseja substituir o save atual pelo backup selecionado.
  - Ao confirmar, o motor (`RestoreService` + `TryMirrorFile`) substitui tanto o arquivo local quanto o espelho do **Steam Auto-Cloud** (`userdata\...\ac\...`), mantendo a proteção contra duplicatas dentro do mesmo pacote.
- **📊 Transparência na Restauração da Nuvem & Histórico**:
  - O resumo da nuvem agora exibe claramente quando arquivos são ignorados (`SkippedCount`) e registra toda restauração da nuvem diretamente no **Histórico do Monitor** com o caminho de destino.

## ✨ Novidades da Versão v1.8.1

- **☁️ Paginação Completa no Google Drive (Sem Limite de 100 Backups)**:
  - `ListBackupsAsync` agora percorre todas as páginas via `NextPageToken` (`PageSize = 200`), permitindo listar e pesquisar **100% dos backups** armazenados no Google Drive, sem ficar travado nos 100 mais recentes.

## ✨ Novidades da Versão v1.8.0

- **🚀 Banner de Notificação de Atualização no App**:
  - Exibe automaticamente um banner destacado no topo do aplicativo sempre que houver nova versão disponível no GitHub, com botões **Atualizar Agora**, **Ver Novidades** e **Dispensar**.
- **📋 Histórico do Monitor Simplificado com Caminhos de Backup e Restauração**:
  - Mensagens curtas e diretas (`[HH:mm]`) exibindo o **caminho completo** onde cada backup é salvo e registrando também todas as **restaurações concluídas** com o diretório de destino.
- **✅ Destaque de Seleção Corrigido em Todas as Listas**:
  - Todas as tabelas (`Jogos Instalados`, `Backups Non-Steam`, `Backups Locais` e `Nuvem`) agora destacam claramente o item selecionado com fundo e borda de acento nos temas Escuro e Claro.

## ✨ Novidades da Versão v1.7.2

- **🎨 Novo Tema Escuro Carbon Graphite (Sem Azulão!)**:
  - Paleta moderna em preto/grafite neutro (`#0D0D11`, `#141419`, `#1A1A21`) com acento violeta (`#A78BFA`) e ações primárias em verde esmeralda (`#10B981`).
- **☀️ Tema Claro 100% Corrigido (Zero Bugs de Contraste)**:
  - Todos os controles (`TextBox`, `ComboBox`, `ButtonSecondaryStyle`, `DataGridColumnHeader`, `DataGridRow` e badges) em `App.xaml` migrados para `DynamicResource` (`BrushInputBg`, `BrushHeaderBg`, `BrushSecondaryBtnBg`, `BrushTextPrimary`), eliminando fundos escuros e textos invisíveis no modo claro.

## ✨ Novidades da Versão v1.7.0

- **🎨 Nova Paleta de Cores & Tema Claro / Escuro (Zero Bugs de Contraste)**:
  - Nova paleta **Obsidian Cyber (Escuro)** com tons profundos de ardósia, ciano vibrante e verde esmeralda moderno.
  - Novo **Tema Claro (Clean Daylight)** com alto contraste WCAG AA/AAA, alternável em 1 clique pelo botão **☀️ / 🌙** no cabeçalho ou em **⚙️ Configurações → Exibição & Janela** (com todos os recursos convertidos para `DynamicResource`).
- **♻️ Aba Restaurar Saves 100% Sem Scroll Externo (Layout em 2 Colunas)**:
  - Remodelagem completa removendo a barra de scroll externa: tabela de backups elástica ocupando o espaço livre acima, e na parte inferior **Destino da Restauração + Conquistas** lado a lado com **⚙️ Opções Avançadas** sempre visíveis (Usuário Destino, Pasta do Perfil, Modo Simulação Dry-Run e Sobrescrita).

## ✨ Novidades da Versão v1.6.1

- **📁 Pasta Padrão de Instalação Corrigida**:
  - O instalador oficial agora instala por padrão em `C:\Program Files (x86)\SteamSaveMigrator` (abandonando o diretório legado `C:\Testew`), solicitando elevação UAC quando necessário.
- **♻️ Aba Restaurar Saves sem Scroll e sem Sobreposição**:
  - Cabeçalho e barra de ações reorganizados em `WrapPanel` compacto (sem sobrepor o título), tabela ajustada e painel de destino compactado para que todos os controles e botões inferiores fiquem visíveis na janela padrão.

## ✨ Novidades da Versão v1.6.0

- **🔄 Atualização Automática via GitHub**:
  - Consulta automaticamente as Releases oficiais de `digao13/SteamSaveMigrator` via API do GitHub.
  - Exibe um badge clicável no cabeçalho quando há nova versão disponível, com download direto com barra de progresso, visualização de notas da versão (changelog) e execução automática do instalador (com opção de modo silencioso).
- **🖥️ Renderização Adaptativa por Resolução & Escala de Interface**:
  - Calcula automaticamente o tamanho ideal da janela com base na área útil real do monitor (`WorkArea` / DPI), centralizando corretamente sem cortar elementos.
  - Presets prontos (**Automático**, **Compacto 1024×680**, **HD 1200×760**, **Full HD 1380×840** e **QHD 1560×920**) + controle de **Zoom/Escala (85% a 125%)** e memória automática do último tamanho/estado da janela.
- **⚙️ Central de Configurações (Ícone de Engrenagem)**:
  - Nova janela dedicada acessível pelo ícone **⚙️** no cabeçalho, organizada em 4 abas (**Exibição & Janela**, **Geral & Sistema**, **Monitor & Nuvem** e **Atualizações**).
- **🎨 Interface Mais Limpa e Compacta**:
  - Cabeçalho simplificado e abas **Fazer Backup** e **Nuvem & Monitor** reorganizadas para exibir a lista de saves na nuvem e todos os controles principais diretamente na janela padrão, sem precisar maximizar ou rolar a tela.

---

## 📸 Fotos do Aplicativo (Capturas de Tela)

### 1. 🎮 Lista de Jogos Instalados & Seleção em Lote
> Filtro em tempo real por nome ou AppID, cálculo automático de espaço em disco, identificação instantânea de saves locais e botões rápidos para seleção em lote.

![Jogos Instalados](docs/screenshots/01_jogos_instalados.png)

---

### 2. 💾 Análise Detalhada & Fazer Backup em Lote
> Selecione o destino do backup, escolha a conta Steam e perfil Windows de origem, e empacote todos os saves com cálculo de integridade SHA-256 e manifesto estruturado.

![Fazer Backup](docs/screenshots/02_fazer_backup.png)

---

### 3. ♻️ Restauração Automática em 1 Clique (Zero Complicação)
> Identifica automaticamente o usuário e caminhos de origem e converte transparentemente para o novo perfil do Windows e nova conta Steam. Suporta visualização de conquistas e histórico de backups locais.

![Restaurar Saves](docs/screenshots/03_restaurar_saves.png)

---

### 4. ☁️ Sincronização em Nuvem (Google Drive) & Monitor de Jogos
> Monitoramento contínuo em segundo plano (System Tray) que detecta quando um jogo é fechado e realiza backup/upload automático para o Google Drive com isolamento seguro de escopo.

![Nuvem & Monitor](docs/screenshots/04_nuvem_e_monitor.png)

---

### 5. 🔍 Diagnóstico e Detecção da Steam
> Detecção profunda do registro do Windows, executáveis, pastas de bibliotecas em múltiplos discos (SSD/HD) e contas Steam ativas na máquina.

![Status da Steam](docs/screenshots/05_status_steam.png)

---

## ✨ Principais Funcionalidades

- **📦 Backup em Lote Multijogos**:
  - Selecione múltiplos jogos e empacote todos com apenas 1 clique.
  - Geração de pacotes ZIP compactados individuais com checksum SHA-256 e manifesto JSON estruturado.
- **⚡ Restauração 100% Automática**:
  - Lê o manifesto original e detecta o perfil de origem (ex: `C:\Users\AntigoUsuario`).
  - Identifica o usuário logado atual (`Environment.UserName`).
  - Traduz automaticamente todas as variáveis de ambiente do Windows (`%USERPROFILE%`, `%APPDATA%`, `%LOCALAPPDATA%`, `%SAVEDGAMES%`, `%DOCUMENTS%`, `%STEAM_USERDATA%`).
  - Modo **Simulação (Dry-Run)** para conferir todas as ações antes de gravar no disco.
- **☁️ Integração com Google Drive**:
  - Sincronize seus backups com sua conta pessoal do Google Drive na nuvem.
  - Baixe e restaure backups remotos com suporte a controle de versão e cotas.
- **🏴‍☠️ Identificação & Backup de Jogos Non-Steam (Correções)**:
  - Aba dedicada para varredura e backup de saves de jogos non-Steam e correções conhecidas (**CODEX, Rune, PLAZA, CPY, HOODLUM, Voices38, Goldberg, EMPRESS, SKIDROW, Fairlight FLT**).
  - Reconhecimento automático inteligente de AppIDs, nomes reais dos jogos (mesmo offline com catálogo integrado e fallback online na Steam API) e arquivos de save.
  - Suporte a adicionar pastas personalizadas de qualquer local do disco ou unidades externas.
  - Geração de backups individuais ou em lote perfeitamente compatíveis com o restaurador automático e nuvem do SteamSaveMigrator.
- **🛡️ Game Watcher (Monitor em Segundo Plano)**:
  - Fica minimizado na bandeja do sistema (System Tray).
  - Detecta automaticamente quando você fecha qualquer jogo da Steam e cria/envia o backup de save atualizado.
- **🏆 Preservação de Conquistas (Achievements)**:
  - Arquiva estatísticas e metadados de conquistas compatíveis com Steamworks.
- **💻 CLI Interativo & Scripts**:
  - Além da interface gráfica moderna em WPF, inclui uma CLI rápida com **Spectre.Console** para automações e servidores.

---

## 📐 Arquitetura do Projeto

```
SteamSaveMigrator
│
├── 🔍 Detectar Steam & Jogos
│       ├── Registro do Windows (HKCU / HKLM) e caminhos padrão
│       ├── Contas de usuário (config/loginusers.vdf e userdata/<SteamID3>)
│       ├── Bibliotecas em múltiplos discos (steamapps/libraryfolders.vdf)
│       └── Manifestos VDF (appmanifest_<appid>.acf)
│
├── 💾 Sistema de Backup
│       ├── Steam Userdata (<SteamPath>/userdata/<SteamID3>/<AppID>)
│       ├── AppData (Local, LocalLow, Roaming)
│       ├── Documents (Documentos, My Games)
│       ├── Saved Games (pasta nativa de jogos do Windows)
│       └── Pacote ZIP com integridade SHA-256 e manifesto JSON
│
├── ♻️ Restauração Transparente
│       ├── Conversão inteligente de caminhos entre perfis de usuário
│       ├── Modo Simulação (Dry-Run)
│       └── Preservação de timestamps e integridade original
│
└── 🔄 Motor de Conversão de Caminhos
        C:\Users\UsuarioOrigem
                  ↓
        %USERPROFILE% / %LOCALAPPDATA% / %APPDATA% / %DOCUMENTS% / %SAVEDGAMES%
                  ↓
        C:\Users\UsuarioDestino
```

---

## 📂 Estrutura do Código-Fonte

- `src/SteamSaveMigrator.Core/`:
  - **Detectors/**: Detecção de instalações Steam, jogos e scanner heurístico de pastas de saves.
  - **Parsers/**: Parser de alta fidelidade para arquivos KeyValues (VDF / ACF) da Valve.
  - **Paths/**: Motor `PathVariableConverter` e resolução de pastas especiais do Windows.
  - **Services/**: Serviços de Backup, Restauração, Google Drive e monitoramento `SteamGameWatcherService`.
- `src/SteamSaveMigrator.Wpf/`:
  - Interface gráfica moderna com MVVM, tema Dark Fluent/Steam, bandeja do sistema (System Tray) e notificações.
- `src/SteamSaveMigrator.Cli/`:
  - Interface de linha de comando para terminal rica em menus interativos.
- `tests/SteamSaveMigrator.Tests/`:
  - Suíte completa de testes automatizados com **xUnit**.

---

## 🔒 Segurança e Boas Práticas para Forks

Este repositório foi **sanitizado e configurado** de acordo com rigorosos padrões de segurança:

- **Nenhum dado pessoal** (nomes reais, Steam IDs privados ou credenciais) está exposto no código ou nos testes.
- **Nenhum arquivo de save pessoal** é versionado: a pasta `backups/` e extensões de arquivos de saves (`*.zip`, `*.sl2`, `*.sav`, `*.dat`) estão protegidas pelo `.gitignore`.
- **Configuração do Google Drive (Passo a Passo Oficial)**:
  Para utilizar o backup e sincronização em nuvem no Google Drive mantendo sua total privacidade e sem limites de cota de terceiros, siga o tutorial rápido abaixo para gerar suas credenciais gratuitas no Google Cloud:
  
  1. **Criar Projeto no Google Cloud**:
     - Acesse o [Google Cloud Console](https://console.cloud.google.com/) e faça login com sua conta Google.
     - Crie um novo projeto (ex: `SteamSaveMigrator`).
  2. **Ativar a Google Drive API**:
     - No menu lateral (☰), vá em **APIs e Serviços** > **Biblioteca**.
     - Procure por `Google Drive API` e clique em **Ativar** (Enable).
  3. **Configurar Tela de Permissão OAuth & Usuário de Teste**:
     - Vá em **APIs e Serviços** > **Tela de permissão OAuth** (OAuth consent screen).
     - Escolha o tipo **Externo** (External) e clique em Criar.
     - Preencha o nome do app (`SteamSaveMigrator`) e seu e-mail de suporte.
     - Avance até a etapa **Usuários de teste** (Test users).
     - **[CRÍTICO]**: Clique em **+ Adicionar usuários** e digite o seu próprio endereço de e-mail do Google (aquele que fará o login no app). Salve e conclua. *(Sem este passo, o Google bloqueará o login com erro `403: access_denied`)*.
  4. **Criar ID do Cliente OAuth (Desktop App)**:
     - No menu lateral, acesse **Credenciais** > **+ Criar Credenciais** > **ID do cliente OAuth**.
     - No tipo de aplicativo, escolha **Aplicativo para Computador** (Desktop App).
     - Clique em **Criar** e depois clique no botão **Fazer o download do JSON** (arquivo com nome `client_secret_...json`).
  5. **Importar no Aplicativo**:
     - Abra o SteamSave Migrator e vá na aba **☁️ Nuvem & Monitor**.
     - Clique em **📁 Importar arquivo 'credentials.json'** e selecione o arquivo baixado (ou renomeie-o para `credentials.json` e coloque na mesma pasta do executável).
     - Clique em **🔑 Conectar Google Drive**. Pronto!

  > 💡 **Nota**: O próprio aplicativo possui um botão **"📄 Abrir no Bloco de Notas"** e visualizador interno na aba *Nuvem & Monitor* com este mesmo guia detalhado.

Para detalhes completos de segurança e privacidade, consulte o documento [SECURITY.md](SECURITY.md).

---

## 🆕 Novidades da Versão 1.5.0

- 🏴‍☠️ **Nova Aba Non-Steam**: Detecção e backup automático de saves para jogos com correções (**CODEX, Rune, PLAZA, CPY, HOODLUM, Voices38, Goldberg, EMPRESS, SKIDROW, FLT**).
- ☁️ **Sincronização em Nuvem Ampliada**:
  - Checkbox para enviar cópia para o Google Drive automaticamente ao concluir backups manuais (individuais e em lote).
  - Botão de envio direto para a nuvem na lista de backups locais da aba *Restaurar Saves*.
  - Upload direto para a nuvem com 1 clique a partir da lista de jogos Non-Steam.
- 📖 **Guia OAuth Interativo**: Tutorial completo integrado no app e exportável para o Bloco de Notas ou Área de Trabalho.
- 🛡️ **Segurança Total para o GitHub**: Código-fonte desacoplado de credenciais fixas, permitindo forks e compilações limpas.
- ⚙️ **Automação de Build e Release**: Script `build-release.ps1` para gestão contínua de versões locais e públicas.

---

## 🚀 Como Executar

### Pré-requisitos
- **Windows 10** ou **Windows 11**
- [.NET SDK 8.0, 9.0 ou 11.0](https://dotnet.microsoft.com/download)

### 1. Clonar o Repositório
```bash
git clone https://github.com/SEU_USUARIO/SteamSaveMigrator.git
cd SteamSaveMigrator
```

### 2. Executar os Testes Automatizados
```powershell
dotnet test
```

### 3. Executar o Aplicativo WPF (Interface Gráfica)
```powershell
dotnet run --project src/SteamSaveMigrator.Wpf/SteamSaveMigrator.Wpf.csproj
```

### 4. Executar a Interface CLI (Terminal)
```powershell
dotnet run --project src/SteamSaveMigrator.Cli/SteamSaveMigrator.Cli.csproj
```

### 5. Compilar em Modo Release
```powershell
dotnet publish src/SteamSaveMigrator.Wpf/SteamSaveMigrator.Wpf.csproj -c Release -r win-x64 --self-contained -o dist/publish_win64
```

---

## 🤝 Como Contribuir

Contribuições são muito bem-vindas! Se você deseja adicionar regras de detecção para novos jogos, sugerir melhorias de desempenho ou traduzir a interface:

1. Leia as diretrizes no [CONTRIBUTING.md](CONTRIBUTING.md).
2. Abra uma [Issue](https://github.com/) para discutir sua proposta.
3. Envie um Pull Request!

---

## 📜 Licença

Distribuído sob a licença **MIT**. Veja o arquivo [LICENSE](LICENSE) para mais detalhes.
