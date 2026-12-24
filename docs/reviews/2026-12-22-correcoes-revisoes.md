# Correções das revisões independentes — 22/12/2026

Este documento acompanha a resolução dos achados da
[revisão de código](2026-12-22-dossie-revisoes-independentes.md) e da
[avaliação prática no VS Code](2026-12-22-avaliacao-pratica-vscode.md).
Os relatórios originais preservam o estado observado antes das correções.
A [preparação da release em 23/12](2026-12-23-release-readiness.md) acrescenta
as versões novas e a validação completa posterior da solução e dos pacotes.

## Implementação e clareza

| Achado | Resolução |
| --- | --- |
| IM01 | Operadores compostos, incrementos, conversões, setters e acessores de eventos que podem executar código de usuário invalidam conservadoramente o estado afetado por callbacks mutáveis. O resultado permanece aberto com uma limitação explícita; não promete interpretar esses corpos com precisão. |
| IM02 | `OkAsync` e `FailAsync` preservam o modelo das fábricas síncronas, encapsulado como awaitable. Argumentos nulos continuam sem continuação normal. |
| AR01 | O token da consulta chega à indexação e à decodificação de metadados, incluindo variantes e tipos recursivos. Cancelamento propaga como cancelamento; índices incompletos não entram no cache. |
| ST01 | A regra de nomes de parâmetros de tipo seleciona `type_parameter`. |
| ST02 | `FlowValue.Join` usa argumentos nomeados e decisões intermediárias explícitas, preservando a operação de união. |

As regressões de efeitos implícitos comparam execução real, análise local e
resumos exportados. Os testes de cancelamento interrompem a indexação durante
a visita ao último atributo, a decodificação e a leitura de tipos; uma consulta
posterior deve funcionar e reutilizar somente dados completos.

Durante a validação de partições apareceu um caso adicional, **IM03**:
`result = flag ? new FirstFailure() : new SecondFailure()` em um parâmetro `out`
perdia a atualização do destino. A reprodução original produzia um Rail aberto,
possivelmente válido ou não inicializado, em vez do erro selecionado. O problema
era anterior à otimização de partições; o corpo equivalente com `if/else` funcionava.
A correção e suas regressões distinguem endereços capturados para escrita de
capturas de valor, que devem continuar sendo snapshots.

Regressões: [efeitos implícitos e fábricas async](../../tests/FlowOnRails.Analyzers.Tests/ImplicitEffectsRegressionTests.cs),
[destinos e snapshots](../../tests/FlowOnRails.Analyzers.Tests/CapturedAssignmentTests.cs)
e [cancelamento de metadados](../../tests/FlowOnRails.Analyzers.Tests/MetadataCancellationTests.cs).

## Desempenho do gerador

**AR02:** foram acrescentados cenários de 100 e 500 métodos com um driver
incremental persistente. A medição e a otimização estão descritas em
[Medição incremental do gerador](2026-12-22-generator-measurements.md).

A otimização elimina partições de parâmetros por valor que o corpo não usa.
Parâmetros por referência e métodos com funções aninhadas preservam a estratégia
anterior. Isso evita trabalho desnecessário sem reutilizar resultados de uma
compilação antiga. Testes verificam equivalência local/metadados e mudanças em
constantes e métodos chamados em outras árvores.
Os casos estão em [SummaryPartitionTests](../../tests/FlowOnRails.Analyzers.Tests/SummaryPartitionTests.cs)
e [SummaryGeneratorIncrementalTests](../../tests/FlowOnRails.Analyzers.Tests/SummaryGeneratorIncrementalTests.cs).

A invalidação global continua existindo: uma edição externa pode alterar o
significado de um corpo cujo texto permaneceu igual. Um cache por texto ou símbolo
sem rastrear dependências introduziria risco de resumos desatualizados. Os tempos
locais não representam a latência da IDE nem garantem desempenho em outros projetos.

## Uso, integração e apresentação

| Achado | Resolução |
| --- | --- |
| UX01 | O guia informa que os adaptadores rejeitam `default(Rail)`; fallback genérico não torna esse estado válido. |
| UX02 | Guias de uso e publicação deixam de depender dos bastidores da auditoria. Histórico e evidências permanecem nos relatórios. |
| UX03 | A documentação explicita uma política e um catálogo por `IServiceCollection`; uma segunda configuração é rejeitada. |
| UX04 | A receita `ProjectReference` inclui Analysis como analyzer, além das referências dos diagnósticos e ações de código. O consumo foi compilado de ponta a ponta. |
| UX05 | Os primeiros exemplos assíncronos incluem o namespace das extensões de tarefas. |
| UXV01 | Os guias explicam `fullSolution` para cobertura HTTP durante a edição e a confirmação pelo build. O diagnóstico continua sendo de fim de compilação. |
| UXV02 | Os guias distinguem hover/ações da lista Problems. `reportInformationAsHint=false` é uma escolha de apresentação opcional, que afeta as informações do C# em geral. |
| UXV03 | Erros do namespace global aparecem na primeira linha. O texto remove linhas vazias redundantes e preserva árvores de namespace, incertezas, estados inválidos e limitações. |
| UXV04 | O status HTTP inválido aponta para a expressão do argumento no atributo, incluindo constantes nomeadas. |
| UXV05 | A ação de switch avisa que adiciona corpos a implementar e mantém os demais casos. O código continua usando `NotImplementedException` como placeholder e preservando o fallback existente. |

As configurações do VS Code são uma exigência de integração do host, não uma
mudança no padrão da extensão C#. Com `openFiles`, `FORHTTP009` continua sem
garantia de aparecer durante a edição. A compilação continua sendo a verificação
de cobertura. O perfil pessoal do usuário não foi alterado.

O consumidor NuGet foi aberto no VS Code com suporte C#. Foram conferidos o
sublinhado no argumento inválido, o hover compacto com ressalvas, a aplicação
de `ResultsWith`, o título da ação de switch, o código produzido e o desaparecimento
da ação após a conclusão. As capturas e os arquivos do consumidor estão em
[evidências das correções](2026-12-22-fixes-evidence/README.md).

## Validação

O componente de analisadores passou **525/525 testes**, sem testes ignorados,
em Release e .NET 10. A rodada inclui efeitos implícitos, cancelamento, partições,
alterações transitivas e os 24 casos de destinos capturados. Dois casos adicionais
de escrita condicional em propriedade/indexador foram acrescentados depois dessa
rodada e verificados separadamente com o grupo de efeitos implícitos.
Esse grupo passou **15/15**, incluindo os dois casos novos. O componente HTTP
passou **185/185**, também sem testes ignorados, usando o motor final.
São **712 casos distintos** cobertos nessas execuções: os 13 casos anteriores do
grupo de efeitos implícitos já estavam entre os 525 da primeira rodada.

A receita `ProjectReference` foi compilada em um consumidor isolado com
**zero warnings e zero erros**. O log SARIF contém `FORFLOW001` e `FORFLOW002`,
sem `CS8785` ou `AD0001`. A verificação visual usou pacotes locais em vez de
referências aos projetos da biblioteca.

Os resultados, as versões e os hashes dos pacotes estão registrados nas
[evidências](2026-12-22-fixes-evidence/validation.json).
Os três pacotes foram reconstruídos com o código final e passaram na verificação
de consumidores isolados: biblioteca base, sete cenários HTTP/MVC, diagnósticos
HTTP, análise habilitada/desabilitada e API pública Analysis sem IDE/Workspaces.
O [log completo](2026-12-22-fixes-evidence/package-verification.txt) foi preservado.

Para repetir as verificações dos componentes a partir da raiz:

```sh
dotnet test tests/FlowOnRails.Analyzers.Tests/FlowOnRails.Analyzers.Tests.csproj -c Release --artifacts-path /tmp/flowonrails-review-check
dotnet test tests/FlowOnRails.AspNetCore.Generators.Tests/FlowOnRails.AspNetCore.Generators.Tests.csproj -c Release --artifacts-path /tmp/flowonrails-review-check
```

O primeiro comando inclui agora os dois casos acrescentados após a rodada de 525.
A verificação dos pacotes usa `python3 scripts/verify-packages.py <diretório-dos-nupkg> --framework net10.0`;
a preparação dos artefatos está em
[Publicação](../publishing.md).

As verificações desta correção usam SDK 10.0.116 e alvo `net10.0`.
Não foi executada a suíte completa da solução nem repetida a matriz .NET 11.
As medições de desempenho são exploratórias. A revisão continua sendo uma
verificação dos cenários descritos, sem certificar ausência de outros defeitos.

Não houve commit, envio ao remoto ou publicação. Alterações anteriores da árvore
de trabalho foram preservadas.
