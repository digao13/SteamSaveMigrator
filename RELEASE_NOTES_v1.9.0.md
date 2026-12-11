# 🚀 SteamSave Migrator v1.9.0

## ✨ Novidades

### 🛡️ Nova Aba: Dados da Steam (Backup Manual para Formatação)
- Criada uma nova aba **Dados da Steam** na interface principal para backup e restauração manual dos dados sensíveis da instalação da Steam antes de formatar o PC ou realizar uma instalação limpa:
  - **`userdata`** *(Recomendado)*: Saves locais/Cloud, screenshots, layouts de controle e atalhos non-Steam.
  - **`config`** *(Recomendado)*: Contas salvas (`loginusers.vdf`), pastas de biblioteca (`libraryfolders.vdf`) e preferências globais (`config.vdf`).
  - **`steamapps\appmanifest_*.acf`** *(Opcional)*: Manifestos para reconhecer jogos já instalados em outros discos após formatar.
  - **Personalizações** *(Opcional)*: `skins`, `controller_base` e `steam.cfg`.
- Restauração com proteção contra Zip Slip, aviso quando a Steam está em execução e criação opcional de backup de segurança antes de sobrescrever arquivos.
- Suporte a restauração a partir de qualquer `.zip` externo de backup dos dados da Steam.

### 🎮 Correção na Detecção de Saves ARTIFACT / Goldberg UplayEmu
- Adicionado suporte automático às pastas `Goldberg UplayEmu Saves`, `uplay_emu` e `Orbit` utilizadas pela scene **ARTIFACT** e emuladores Ubisoft/Uplay.
- Adicionado mapeamento dedicado de IDs Uplay/Ubisoft (`UplayAppNameCache`), identificando corretamente jogos como **Rayman Legends Retold** (`5782` / `5731`) na aba **Backups Non-Steam** sem depender da API da Steam.

### 🧪 Testes
- Adicionados testes unitários para detecção de `Goldberg UplayEmu Saves` / *Rayman Legends Retold* e para o ciclo completo de inspeção, backup e restauração de dados da Steam (`SteamInstallationBackupTests`).
