# Avaliação prática de uso no VS Code — 22/12/2026

## Resultado e leitura rápida

O pacote funcionou em consumidores NuGet reais no VS Code: restauração,
autocomplete, importação de extensões assíncronas, ações de código, geração de
registro HTTP e navegação para o código gerado. O principal problema de uso
confirmado foi a cobertura HTTP não aparecer durante a edição com o escopo padrão
da extensão C#, embora a compilação emitisse o aviso e a aplicação retornasse um
problema genérico 500. A análise de toda a solução fez o aviso aparecer.

Esta rodada complementa o
[dossiê das quatro revisões independentes](2026-12-22-dossie-revisoes-independentes.md).
As observações abaixo vieram de interação com a IDE e execução dos consumidores;
não são inferências de screenshots simuladas ou apenas dos descritores no fonte.
Esta coleta ocorreu antes das correções à biblioteca. As resoluções e a nova
verificação visual estão no
[relatório de correções](2026-12-22-correcoes-revisoes.md#uso-integração-e-apresentação).

| ID | Prioridade | Observação | Natureza |
| --- | --- | --- | --- |
| [UXV01](#uxv01) | P2 | FORHTTP009 ausente no escopo padrão de arquivos abertos; presente na compilação e com fullSolution | Lacuna de integração no fluxo padrão da IDE |
| [UXV02](#uxv02) | P3 | Resumos e ações existem mesmo quando Problems informa que não há problemas | Descoberta depende do hover e da apresentação do host |
| [UXV03](#uxv03) | P3 | Resumos detalhados tornam a lista de informações extensa e difícil de percorrer | Custo visual observado, sem medição com usuários |
| [UXV04](#uxv04) | P3 | Status inválido é sublinhado no nome do método, não no argumento do atributo | Localização pouco precisa do diagnóstico |
| [UXV05](#uxv05) | P3, opcional | A ação de completar switch introduz um throw sem avisá-lo no título | Melhorar comunicação de um comportamento deliberado |

## Ambiente, método e limites

Foram usados VS Code **1.151.1**, extensão Microsoft C# **11.10.7**, .NET Install
Tool **3.2.0**, servidor Roslyn **5.14.0-1.26561.8**, SDK **10.0.116** e runtime
**10.0.16**, em Linux x64. A janela tinha 1440 × 900 pixels em um desktop oculto
de 1440 × 1000, com tema Dark 2026. O desktop foi encerrado ao concluir a coleta.

O perfil, as cópias das extensões e os projetos consumidores ficaram em pastas
temporárias. Não foram usados C# Dev Kit, ReSharper, Error Lens ou Error Gutters.
Os pacotes foram os artefatos locais `FlowOnRails 0.4.0` e
`FlowOnRails.AspNetCore 0.2.0`, preparados em 21/12; não foram usados
ProjectReference nem pacotes publicados remotamente. As versões e hashes exatos
estão em [environment-and-results.json](2026-12-22-vscode-evidence/environment-and-results.json).

As ações foram procuradas sobre o identificador/keyword correspondente, com o
projeto carregado. Comparações de configuração reiniciaram o servidor C#.
Filtros de texto de Problems ficaram vazios. O modo padrão de geradores era
Balanced; alterações de configuração/código foram conferidas após carregamento
ou salvamento, sem interpretar telas transitórias como defeitos persistentes.

Não houve suíte completa, benchmark, estudo com participantes, teste de outras
resoluções/temas, leitor de tela, depurador, Fix All ou inspeção visual de todos
os tipos de mensagem. A árvore por namespaces não foi exercitada: os erros dos
consumidores estavam no namespace global. Também não se verificou preview de
edits, edição de interfaces em arquivos separados ou todos os casos de retorno
HTTP. Os resultados se limitam às versões e aos percursos registrados.

## UXV01

**P2 — A ausência de tradução HTTP fica fora da experiência padrão de edição.**

O consumidor configurou `TranslateEachType` para `MissingCustomer`, registrou um
catálogo válido para outro erro e retornou `MissingCustomer` em um endpoint. Os
dois arquivos C# estavam abertos. Com a configuração padrão
`dotnet.backgroundAnalysis.analyzerDiagnosticsScope = openFiles`, o editor não
sublinhou o endpoint e Problems informou que não havia problemas. Compilar o
mesmo consumidor produziu **FORHTTP009**.

![Endpoint sem aviso na configuração padrão](2026-12-22-vscode-evidence/11-http-openfiles.png)

Com `analyzerDiagnosticsScope = fullSolution`, o aviso apareceu na IDE, com nome
do erro e orientação para registrar um mapa ou selecionar uma regra genérica.
Não foi necessário habilitar `FlowOnRailsEnableFlowAnalysis` para a análise HTTP.

![Aviso com análise de toda a solução](2026-12-22-vscode-evidence/12-http-fullsolution.png)

O impacto foi verificado em execução: sem mapa, `GET /customer` retornou
`500 application/problem+json`, com título `Internal Server Error`. Após adicionar
o mapa pelo editor e salvar, o aviso desapareceu; a compilação ficou sem warnings
ou erros e a resposta foi `404`, com título `Customer not found`.
As [respostas antes](2026-12-22-vscode-evidence/http-fallback.json) e
[depois](2026-12-22-vscode-evidence/http-mapped.json) foram capturadas em localhost.
O fallback corresponde ao contrato do runtime; a lacuna é o aviso indisponível
no fluxo padrão, não uma falha da resposta genérica.

No fonte, os descritores recebem `WellKnownDiagnosticTags.CompilationEnd` e o
analisador usa `RegisterCompilationAction`:
[EndpointMappingAnalyzer.cs:20](../../src/FlowOnRails.AspNetCore.Generators/EndpointMappingAnalyzer.cs#L20).
Isso é coerente com a diferença observada entre os escopos. Não se demonstrou um
erro do algoritmo de cobertura nem se recomenda remover essa classificação sem
validar a análise que depende da compilação inteira.

**Ação recomendada:** incluir um percurso verificável de VS Code na integração,
explicando o requisito de escopo e a validação por build. Avaliar separadamente se
a ferramenta consegue comunicar que a cobertura não está disponível no escopo
atual. A opção testada foi:

```json
"dotnet.backgroundAnalysis.analyzerDiagnosticsScope": "fullSolution"
```

Não se mediu seu custo em soluções grandes. **Aceite:** um consumidor deve saber
quando a checagem ocorre; o exemplo sem mapa precisa produzir FORHTTP009 no
percurso documentado e perder o aviso após a correção.

## UXV02

**P3 — “Sem problemas” não significa ausência de resumos de fluxo.**

Após habilitar `FlowOnRailsEnableFlowAnalysis`, os resumos apareceram no hover e
a ação ResultsWith funcionou. Entretanto, com a configuração padrão da extensão
C# `dotnet.diagnostics.reportInformationAsHint = true`, Problems continuou vazio.
A tela abaixo mostra o resumo e o painel simultaneamente.

![Resumo no hover e painel vazio](2026-12-22-vscode-evidence/08-default-hover-empty-panel.png)

A [ação no modo padrão](2026-12-22-vscode-evidence/09-default-resultswith-action.png)
também foi observada. Portanto, não houve falha de carregamento do code fix.
Ao usar `reportInformationAsHint = false` e reiniciar o servidor C#, os resumos
passaram a integrar a lista de informações e seus sublinhados ficaram mais
evidentes. Essa configuração altera a apresentação de informações C# em geral.

**Ação recomendada:** mostrar onde o consumidor deve procurar o resumo e como
confirmar que a análise está ativa. Apresentar a opção abaixo como escolha de
visualização, sem promovê-la a requisito de funcionamento:

```json
"dotnet.diagnostics.reportInformationAsHint": false
```

**Aceite:** o guia não deve usar a presença de itens em Problems como única prova
de ativação, nem sugerir que a severidade de todos os resumos vire warning.

## UXV03

**P3 — O conteúdo útil no hover ocupa muito espaço na lista de informações.**

No modo que apresenta informações em Problems, o primeiro resumo de chamada
ocupou cinco linhas visuais, incluindo separadores vazios. No painel de cerca
de 280 pixels, apareceram apenas os primeiros itens de um arquivo pequeno.
Havia **sete diagnósticos FORFLOW e cinco CA1050** nesse cenário; os CA1050 são
do analisador .NET, não do FlowOnRails.

![Mensagens multilinha no painel](2026-12-22-vscode-evidence/02-information-panel.png)

O [hover de um contrato aberto](2026-12-22-vscode-evidence/05-open-contract-hover.png)
expôs os tipos conhecidos, possibilidade de outros erros, Rail não inicializado
e limite de análise. A informação é relevante. A dificuldade é reutilizar a mesma
composição longa como item de navegação em Problems. Chamadas simples de sucesso
também geram itens, aumentando o volume ao escolher a apresentação em lista.

O formato é construído em
[ErrorFlowMessage.cs:63](../../src/FlowOnRails.Analyzers/ErrorFlowMessage.cs#L63).
Não há aqui uma medição de velocidade de leitura ou comprovação de confusão de
usuários; o espaço ocupado e a rolagem são observações diretas da interface.

**Ação recomendada:** experimentar uma primeira linha mais informativa, menos
linhas vazias e uma escolha explícita de verbosidade para chamadas triviais.
Comparar o resultado no hover e em Problems, preservando limitações e contratos
abertos. Não truncar informação de solidez apenas para encurtar a mensagem.

## UXV04

**P3 — O status HTTP inválido é apontado longe do valor a corrigir.**

Com `[HttpProblem(399)]` na linha 5, **FORHTTP004** destacou `Denied` na linha 6.
A mensagem foi objetiva: o status precisa estar entre 400 e 599. Porém, consultar
o hover sobre `399` exibiu a ajuda de `System.Int32`, não a explicação do erro.

![Localização do erro de status](2026-12-22-vscode-evidence/10-http-status-location.png)

O gerador passa `methodLocation` para InvalidStatus:
[ProblemGenerator.cs:196](../../src/FlowOnRails.AspNetCore.Generators/ProblemGenerator.cs#L196).
O problema desapareceu após editar o status para um valor válido e salvar. Não
foi constatada persistência incorreta do diagnóstico após a atualização terminar.

**Ação recomendada:** usar a localização do argumento do atributo para status
inválido, com fallback para o método quando o argumento não tiver localização
aplicável. **Aceite:** clicar em FORHTTP004 e passar o mouse sobre o argumento
levam ao valor que precisa ser corrigido, inclusive com expressão constante.

## UXV05

**P3, opcional — A ação do switch comunica inserção de casos, mas omite o placeholder.**

O menu apresentou **Add cases for known errors (keep other cases)**. Ao aplicar,
o code fix preservou `CustomerNotFound => -1` e `_ => -2`, adicionando:

```csharp
AccessDenied => throw new NotImplementedException(),
```

A ação desapareceu ao completar os casos conhecidos, como esperado. A reprodução
de execução com o mesmo erro retornou `-2` antes da ação e lançou
`NotImplementedException` depois. O lançamento foi capturado pelo consumidor de
verificação: [resultado](2026-12-22-vscode-evidence/switch-runtime-results.json).

Isso é um comportamento **deliberado e documentado**, não um bug de geração.
A melhoria sugerida é comunicar o trabalho pendente no próprio momento da ação:
por exemplo, um título que mencione stubs a implementar, ou navegação/seleção
para o novo corpo. Não se sugere remover o fallback, gerar um tratamento de
domínio arbitrário ou esconder o lançamento.

Locais: [título:42](../../src/FlowOnRails.CodeFixes/CompleteErrorSwitchCodeFixProvider.cs#L42)
e [placeholder:103](../../src/FlowOnRails.CodeFixes/CompleteErrorSwitchCodeFixProvider.cs#L103).
O [menu real](2026-12-22-vscode-evidence/04-switch-action.png) e os fontes
[antes](2026-12-22-vscode-evidence/core-after-resultswith.cs.txt)/
[depois](2026-12-22-vscode-evidence/core-after-switch.cs.txt) estão preservados.

## Percursos que funcionaram

- **Primeiro consumidor:** a extensão restaurou o pacote local. Sem o opt-in,
  não houve resumos FORFLOW. A API síncrona ofereceu Bind, Check e Map no
  [autocomplete](2026-12-22-vscode-evidence/01-autocomplete-rail.png).
- **Nulabilidade:** `TryUnwrap(out var value, out var error)` permitiu acessar
  `value.Length` no ramo de sucesso, sem warning de nulabilidade. Isso foi
  conferido no editor e na compilação do consumidor.
- **Contrato de interface:** ResultsWith adicionou os dois atributos no lugar
  esperado e atualizou o resumo da interface, mantendo o contrato aberto.
  [Captura após aplicação](2026-12-22-vscode-evidence/03-resultswith-applied.png).
- **Descoberta assíncrona:** tentar Map sobre Task não compila, pois o operador
  é MapAsync. Ao digitar Map, o autocomplete sugeriu
  [MapAsync e seu namespace](2026-12-22-vscode-evidence/06-async-name-discovery.png),
  mesmo antes da importação. Com o nome correto, a ação padrão do C# ofereceu
  [using FlowOnRails.Extensions.Tasks](2026-12-22-vscode-evidence/07-async-import-action.png).
  Aplicá-la resolveu o erro; o consumidor compilou sem warnings ou erros.
  Não se confirmou uma barreira de importação nessa IDE. A sugestão documental
  UX05 da revisão anterior continua útil para exemplos autossuficientes.
- **Correção HTTP:** adicionar o mapa pelo editor atualizou o diagnóstico sem
  reiniciar a IDE. O [catálogo salvo](2026-12-22-vscode-evidence/14-http-map-added.png)
  ficou sem problemas; build e resposta HTTP confirmaram a mudança.
- **Código gerado:** F12 em AddApiProblems abriu a
  [declaração de registro gerada](2026-12-22-vscode-evidence/15-generated-registration.png),
  permitindo conferir sua chamada de registro e validação de argumento.

## Prioridade e continuidade

UXV01 deve acompanhar a preparação da release: o consumidor precisa conhecer a
diferença entre cobertura na edição e no build. UXV02 e UXV04 são ajustes pequenos
de descoberta/localização. UXV03 requer comparar alternativas visuais antes de
mudar o formato; UXV05 é uma melhoria opcional da ação existente.

Esses itens não substituem IM01 e UX01, já confirmados na revisão independente.
Não surgiu justificativa para reestruturar amplamente a biblioteca ou criar uma
extensão própria de VS Code com base apenas nesses percursos.

Os [fontes e instruções de reprodução](2026-12-22-vscode-evidence/README.md)
preservam os casos. Nenhuma alteração de produção, commit ou publicação foi feita
nesta rodada. As verificações funcionais foram dirigidas aos consumidores.
