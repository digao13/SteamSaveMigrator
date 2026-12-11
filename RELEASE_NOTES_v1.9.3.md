## Correções e Melhorias — v1.9.3

### Uniformização Visual das Tabelas e Seleção de Linhas
- **Altura uniforme na seleção da tabela**: Corrigido o estilo global `DataGridCell` e `DataGridRow` (`App.xaml`), alterando o alinhamento da célula para `Stretch` (`MinHeight="42"`, `Padding="12,6"`) e vinculando `BorderBrush`, `BorderThickness` e `VerticalContentAlignment` no `ControlTemplate`. Agora toda a linha selecionada preenche a mesma altura de ponta a ponta, eliminando os degraus entre colunas de texto e botões.
- **Badges padronizados na coluna Correção**: Os badges (`Rune`, `UplayEmu`, `GSE Saves`, etc.) agora possuem largura mínima padronizada (`MinWidth="78"`, `MaxWidth="112"`), texto centralizado e alinhamento vertical uniforme.
- **Alinhamento da coluna Ações**: Ajustado o espaçamento vertical dos botões de ação para acompanhar o alinhamento centralizado da linha.
