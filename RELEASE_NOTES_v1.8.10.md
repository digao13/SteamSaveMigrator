# 🎮 SteamSave Migrator v1.8.10 - Proteção contra Limite da API do GitHub

Esta versão elimina o erro **"Limite de requisições da API do GitHub atingido"** no verificador de atualizações automáticas.

---

### ✨ O que há de novo na v1.8.10

#### 1. ⚡ Cache Condicional com ETag (`304 Not Modified`)
- O verificador de atualizações agora envia o cabeçalho `If-None-Match` utilizando a última `ETag` salva em cache local (`%LocalAppData%\SteamSaveMigrator\github_update_cache.json`).
- Quando não há uma nova release publicada, o GitHub responde `304 Not Modified`, **sem consumir a cota de 60 requisições/hora da API pública**.

#### 2. 🛡️ Fallback Automático sem Cota de API
- Caso o IP público ainda assim atinja o limite da API (`403` / `429`), o aplicativo consulta automaticamente o redirecionamento web oficial de `/releases/latest` no GitHub (que não depende da API REST) para detectar a versão mais recente e os links de download.
- Se a rede web também falhar, o último resultado válido em cache é utilizado como contingência.