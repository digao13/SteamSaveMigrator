## Correções e Melhorias — v1.9.2

### Correção na Tabela de Saves Non-Steam
- **Fonte `UplayEmu` padronizada**: Alterado o nome da fonte exibida na coluna **Correção** de `ARTIFACT / UplayEmu` para `UplayEmu` (mantendo a detecção das pastas `Goldberg UplayEmu Saves` e `uplay_emu`), eliminando a quebra/alargamento indesejado na linha da tabela.
- **Proteção de largura na coluna Correção**: Definida largura máxima (`MaxWidth="120"`) com reticências automáticas (`TextTrimming="CharacterEllipsis"`) e `ToolTip` exibindo o nome completo ao passar o mouse.

### Exibição do que está sendo corrigido na Atualização
- **Notas detalhadas no Updater**: A aba **Configurações → Atualizações** agora exibe claramente o título *"O que está sendo corrigido / Novidades da versão"* com o conteúdo completo das notas da release geradas no deploy do GitHub.
- **Fallback automático do repositório**: Caso a API do GitHub esteja limitada ou sem corpo na release, o aplicativo busca automaticamente o arquivo `RELEASE_NOTES_vX.Y.Z.md` diretamente do repositório no GitHub e formata os tópicos para leitura limpa.
