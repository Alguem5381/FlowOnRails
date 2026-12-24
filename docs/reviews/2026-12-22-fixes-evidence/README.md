# Evidências das correções no VS Code

Consumidor NuGet isolado, VS Code 1.151.1 e extensão C# 11.10.7, em Linux.
As configurações usadas e os hashes dos pacotes e imagens estão em
[validation.json](validation.json). O desktop temporário foi encerrado após a
coleta. O perfil pessoal do usuário não foi alterado.
O [log dos consumidores finais](package-verification.txt) registra a verificação
dos pacotes reconstruídos após todas as mudanças internas.

| Captura | Comportamento conferido |
| --- | --- |
| [Localização do status](ui-status-fixed.png) | FORHTTP004 sublinha o argumento `399`; o hover explica o intervalo válido. |
| [Mensagem compacta](ui-compact-message.png) | O erro conhecido aparece na primeira linha; incertezas e limitações continuam visíveis. |
| [Título do switch](ui-switch-title.png) | A ação informa que adiciona corpos a implementar e preserva os outros casos. |
| [Switch produzido](ui-switch-applied.png) | O caso conhecido contém `NotImplementedException`; o fallback existente permanece. |
| [Depois da conclusão](ui-switch-no-pending.png) | A ação de completar casos deixa de ser oferecida. |

Também foi aplicada a ação de contrato `ResultsWith`. Corrigir o status de 399
para 404 eliminou o erro do atributo e atualizou a cobertura do endpoint após a
geração. As informações de outros analisadores C# que aparecem nas capturas não
são diagnósticos FlowOnRails.

Os arquivos [Program.cs](Program.cs.txt), [ApiProblems.cs](ApiProblems.cs.txt) e
[Consumer.csproj](Consumer.csproj.txt) preservam o consumidor após as ações.
Os pacotes da coleta visual antecedem a otimização interna de partições do gerador
e a correção de destinos capturados; os hashes da validação final são registrados
separadamente. Essas mudanças internas não alteram os textos, as localizações
ou as ações mostradas nessas capturas.

A coleta original, anterior às correções, permanece em
[2026-12-22-vscode-evidence](../2026-12-22-vscode-evidence/README.md).
O [relatório de correções](../2026-12-22-correcoes-revisoes.md) descreve o conjunto
completo de mudanças e verificações.
