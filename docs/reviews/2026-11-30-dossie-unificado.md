# Dossiê Unificado de Auditoria — Ecossistema FlowOnRails (Antigravity + Codex)

**Data:** 30 de novembro de 2026<br>
**Base auditada:** Branch `release/0.4.0` (commit `eee7cf8`), `FlowOnRails` `0.4.0`, `FlowOnRails.Analysis` `0.4.0`, `FlowOnRails.AspNetCore` `0.2.0` + alterações locais não commitadas preservadas.<br>
**Origem:** Consolidação sem perda de escopo das duas auditorias independentes (*double-blind*):
- **AGY:** Auditoria Antigravity (`BUG-01..10`, `ARCH-01..06`, `API-01..06`, `SMELL-01..04`, `STYLE-01..03`, `DOC-01..03`, `IDEA-01..14`)
- **Codex:** Auditoria Codex (`B01..B04`, `A01..A03`, `R01..R06`, `D01..D02`, `S01..S02`, `P01`, `F01..F10`)

> [!IMPORTANT]
> Cada item traz sua rastreabilidade cruzada (`[AGY | Codex]`), tipo de evidência (**Reproduzido**, **Inspeção** ou **Risco Fundamentado**) e prioridade técnica para orientar o plano conjunto da atualização.

---

## 1. Bugs e Falhas Comportamentais Confirmadas (`UBUG-01` a `UBUG-12`)

### UBUG-01 — `ErrorFlowAnalyzer` analisa inicializador de parâmetro default em vez do corpo do método `[AGY: BUG-01]`
- **Prioridade:** P1 (Crítica — Onda 1) · **Evidência:** Reproduzido
- **Localização:** [ErrorFlowAnalyzer.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analyzers/ErrorFlowAnalyzer.cs#L87-L125) (linha 93)
- **Causa:** `var operationBlock = operationContext.OperationBlocks.FirstOrDefault();`. Em métodos com qualquer parâmetro opcional (ex.: `CancellationToken ct = default`, `int retries = 3`), o Roslyn entrega `IParameterInitializerOperation` em `OperationBlocks[0]` antes de `IMethodBodyOperation`.
- **Efeito:** O CFG construído é o da expressão default (`FlowValue.Bottom`). `FORFLOW001` reporta falsamente `"No normal result was identified for this method in the supported flow."` (escondendo 100% dos erros reais retornados pelo método) e **todos os `FORFLOW002` do corpo somem**. Membros com múltiplos inicializadores também têm apenas o primeiro bloco inspecionado.
- **Correção consensuada:** Selecionar exclusivamente o bloco de corpo (`IMethodBodyBaseOperation` / `IBlockOperation` principal) para o resumo de declaração `FORFLOW001` e separar as observações de `FORFLOW002` nos blocos de inicializadores — **sem fundir os CFGs** dos inicializadores com o corpo como se fossem uma execução única.

---

### UBUG-02 — `EndpointMappingAnalyzer` lança `AD0001` ao inspecionar árvore sintática de outra compilação `[Codex: B01]`
- **Prioridade:** P1 (Crítica — Onda 1) · **Evidência:** Reproduzido
- **Localização:** [EndpointMappingAnalyzer.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.AspNetCore.Generators/EndpointMappingAnalyzer.cs#L482-L485) e [EndpointMappingAnalyzer.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.AspNetCore.Generators/EndpointMappingAnalyzer.cs#L507-L516)
- **Causa:** `ReadEndpoint` e `ContainsConverter` assumem que qualquer `DeclaringSyntaxReferences` pertence à compilação atual e chamam `_compilation.GetSemanticModel(body.SyntaxTree)`. Quando o handler/helper vem de outro projeto via `CompilationReference`, a `SyntaxTree` pertence à compilação produtora.
- **Efeito:** Lança `ArgumentException: SyntaxTree is not part of the compilation` (`AD0001`), abortando o analisador HTTP na compilação inteira.
- **Correção consensuada:** Verificar `SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, _compilation.Assembly)` e `_compilation.ContainsSyntaxTree(body.SyntaxTree)` antes de abrir o `SemanticModel`, reportando `FORHTTP010` para handlers externos cujo corpo `IResult` não está na compilação local e garantindo continuidade da análise nos demais endpoints independentes.

---

### UBUG-03 — `SummaryCodec.Join` lança `IndexOutOfRangeException` em variantes com `ParameterOutputs` heterogêneos `[Codex: B02]`
- **Prioridade:** P1 (Alta — Onda 1) · **Evidência:** Reproduzido (com payload inconsistente construído; não há evidência de que o produtor atual ou legado real emita espontaneamente essa combinação)
- **Localização:** [SummaryCodec.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/SummaryCodec.cs#L145-L169) e [MetadataSummaries.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/MetadataSummaries.cs#L90-L97)
- **Causa:** `ReadSummary` aceita `outputCount == 0` ou `outputCount == method.Parameters.Length`, mas `Join` indexa `second.ParameterOutputs[parameterIndex]` assumindo comprimentos idênticos entre variantes; a `IndexOutOfRangeException` resultante não é capturada pelo filtro `when` de `MetadataSummaries.Read`.
- **Efeito:** Metadados malformados derrubam `AnalyzeMethod` / analisadores consumidores com `AD0001` em vez de degradar para contrato aberto com `MetadataInvalid`.
- **Correção consensuada:** Definir representação canônica / validar comprimentos de `ParameterOutputs` em todas as variantes antes do `Join` (rejeitando inconsistências com `InvalidDataException` ou normalizando `0` para saídas desconhecidas de tamanho `Parameters.Length`).

---

### UBUG-04 — Sintaxe de consulta LINQ (`from ... in ... select ...`) falha na análise estática com perda de precisão `[AGY: BUG-02]`
- **Prioridade:** P2 Prioritário (Onda 2 — perda de precisão com resultado aberto, não falsa certificação) · **Evidência:** Reproduzido
- **Localização:** [MethodFlowAnalysis.Operations.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/MethodFlowAnalysis.Operations.cs#L356-L367), [MethodFlowAnalysis.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/MethodFlowAnalysis.cs#L262-L276) e [MethodFlowAnalysis.RailOperations.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/MethodFlowAnalysis.RailOperations.cs#L64-L180)
- **Causa:** (1) `EvaluateOperationCore` não trata `ITranslatedQueryOperation` (`Unsupported value operation: TranslatedQuery`); (2) `EvaluateInvocation` intercepta métodos de instância de `RailFor<T>` e os envia a `EvaluateRailOperation`, que não modela `Select` nem `SelectMany` (`Unsupported rail operator: SelectMany` / `Select`).
- **Efeito:** Expressões LINQ sobre `RailFor<T>` perdem todos os erros conhecidos e retornam `Error (+ subtypes)` aberto (`HasUnknownErrors = true`), gerando `FORHTTP010` em endpoints que usam LINQ.
- **Correção consensuada:** Desembrulhar `ITranslatedQueryOperation.Operation` em `EvaluateOperationCore` e modelar `Select` / `SelectMany` em `EvaluateRailOperation`.

---

### UBUG-05 — `BindPattern` perde precisão em variáveis de padrões `or`/`and` e designação de padrões recursivos `[AGY: BUG-03]`
- **Prioridade:** P2 Prioritário (Onda 2 — perda de precisão com resultado aberto) · **Evidência:** Reproduzido
- **Localização:** [MethodFlowAnalysis.Conditions.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/MethodFlowAnalysis.Conditions.cs#L211-L218)
- **Causa:** `BindPattern` verifica apenas `if (pattern is IDeclarationPatternOperation { DeclaredSymbol: { } symbol })` no nó raiz, ignorando `IBinaryPatternOperation` (`case (ErrA or ErrB) and var matched:`) e `IRecursivePatternOperation` (`if (err is BaseErr { Code: 1 } specific)`).
- **Efeito:** A variável de padrão não é registrada no `FlowState`; ao ser lida, vira `UnknownValue` (`Error` aberto ou perda de `IsExact = true` em tipos não selados).
- **Correção consensuada:** Vincular `IRecursivePatternOperation.DeclaredSymbol` apenas para a designação do **objeto inteiro** (nunca propagar o valor do erro externo para variáveis extraídas de subpadrões de propriedades!) e cobrir formas válidas de `and`/`or` conforme as regras semânticas de escopo/definição definitiva do C#, mantendo aproximação conservadora nos demais casos.

---

### UBUG-06 — Decisão de Contrato: `Equals`, `GetHashCode` e `==`/`!=` lançam `InvalidOperationException` em `default` `[AGY: BUG-04]`
- **Prioridade:** Decisão Explícita de Contrato (Onda 3 ou próxima versão de runtime) · **Evidência:** Reproduzido / Protegido por teste atual
- **Localização:** [Rail.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails/Base/Rail.cs#L129-L160), [RailFor.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails/Base/RailFor.cs#L91-L128) e [RailStateTests.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/tests/FlowOnRails.Tests/RailStateTests.cs#L24)
- **Contexto e Consenso:** `Equals` e `GetHashCode` leem `IsSuccess` e lançam `InvalidOperationException` em `default`, o que hoje é **deliberadamente exigido por `RailStateTests.cs:24`** e coerente com a regra geral de `operation-semantics.md`. Ambos os revisores recomendam como contrato futuro que `default` seja igual apenas a `default` do mesmo tipo, diferente de qualquer rail válido e sem lançar exceção em `Equals`/`GetHashCode`/`==`/`!=` (mantendo `InvalidOperationException` em `IsSuccess`, `IsFailure`, `TryUnwrap`, `Match` e operadores), mas tratando isso como **mudança explícita de contrato autorizada pelo mantenedor**, nunca como correção silenciosa.

---

### UBUG-07 — `FORFLOW003` (completar `switch` de erros) falha em funções locais não invocadas e lambdas externas `[AGY: BUG-05 | Codex: B04]`
- **Prioridade:** P2 (Média-Alta) · **Evidência:** Reproduzido por ambas as análises
- **Localização:** [FlowQueries.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/FlowQueries.cs#L28-L72)
- **Causa:** `ErrorsAt` seleciona `expression.Ancestors().OfType<BaseMethodDeclarationSyntax>().FirstOrDefault()`, pulando `LocalFunctionStatementSyntax` e `LambdaExpressionSyntax` (ex.: handlers Minimal API `app.MapGet("/x", () => { ... switch (err) ... })`) e analisando apenas o método externo, cujo CFG não executa funções locais soltas nem callbacks passados a métodos externos.
- **Correção:** Resolver o símbolo executável imediatamente envolvente (`GetEnclosingSymbol` / função aninhada) e consultar `ErrorFlowAnalysis.AnalyzeExpressions` (ou reutilizar o mesmo resolvedor de corpo + expressão).

---

### UBUG-08 — Lacunas de reconhecimento sintático e semântico no `EndpointMappingAnalyzer` `[AGY: BUG-07 | Codex: B03]`
- **Prioridade:** P2 (Onda 2) · **Evidência:** Reproduzido
- **Localização:** [EndpointMappingAnalyzer.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.AspNetCore.Generators/EndpointMappingAnalyzer.cs)
- **Cinco subproblemas e consenso de implementação:**
  1. **Argumentos nomeados fora de ordem (`[Codex: B03]`, linhas 236, 474, 1085):** `LastArgument(call)` e `Arguments[0]` dependem da ordem textual em vez de `IArgumentOperation.Parameter`. Corrigir na Onda 2.
  2. **Retorno via `switch` expression e condicionais (`[AGY: BUG-07a]`, `IsReturned` linhas 878–890):** Reconhecer na Onda 2 braços de `switch` expression (distinguindo-os da expressão governante e de `when` guards) e distinguir `WhenTrue`/`WhenFalse` de `Condition` em `ConditionalExpressionSyntax`.
  3. **Convenções nativas de rota (`[AGY: BUG-07b]`, `IsBuilderConvention` linhas 980–991):** Reconhecer semanticamente na Onda 2 convenções puramente declarativas como `RequireCors` e `RequireRateLimiting` (com testes de preservação de escopo), **sem** generalizar que qualquer convenção ou `AddEndpointFilter` (que pode interceptar/curto-circuitar respostas) é transparente.
  4. **Catálogo gerado em outro assembly (`[AGY: BUG-07c]`, `IsGeneratedCatalog` linhas 971–978):** Um atributo marcador simples não basta porque os métodos `[HttpProblem]` são tipicamente `private` e não aparecem em reference assemblies; exige exportar os contratos mapeados em metadados públicos estáveis ou manter `FORHTTP010` documentado nesta versão e implementar o protocolo externo na seguinte.
  5. **Conflitos estáticos e divergência em `RulesConflict` (`[AGY: BUG-07d]`, linhas 411–422):** Alinhar `Includes` com `ErrorSelection.ReopensExcludedRange` através da suíte diferencial (`UARCH-03`).

---

### UBUG-09 — `ProblemGenerator` armazena `ImmutableArray<Diagnostic>` em `record` do pipeline incremental `[AGY: BUG-06]`
- **Prioridade:** P2 (Onda 2) · **Evidência:** Inspeção
- **Localização:** [ProblemGenerator.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.AspNetCore.Generators/ProblemGenerator.cs#L57-L68) e [ProblemGenerator.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.AspNetCore.Generators/ProblemGenerator.cs#L388)
- **Causa e Consenso:** `Sources` já é projetado de forma equatável antes da emissão de código, mas `Profile` carrega `ImmutableArray<Diagnostic>` (comparação referencial + `Location`/`SyntaxTree`). Separar os diagnósticos em coleção com comparação estrutural de valor, reconstruindo `Diagnostic` com localização fiel na etapa de saída.

---

### UBUG-10 — Limitação espúria em `rail.Equals(...)`, testes de interface em `Error` e chave `Span` em `ErrorFlowAnalyzer` `[AGY: BUG-09]`
- **Prioridade:** P2/P3 · **Evidência:** Reproduzido (`Equals` e interface) / Inspeção (`Span`)
- **Localização:** [MethodFlowAnalysis.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/MethodFlowAnalysis.cs#L262-L276), [MethodFlowAnalysis.Conditions.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/MethodFlowAnalysis.Conditions.cs#L189-L209) e [ErrorFlowAnalyzer.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analyzers/ErrorFlowAnalyzer.cs#L126)
- **Detalhes:** (1) Ignorar métodos de `object`/`IEquatable` (`Equals`, `GetHashCode`, `ToString`) em `EvaluateRailOperation`; (2) considerar interfaces em `FilterType` para tipos `sealed` conhecidos; (3) evitar `ToDictionary` vulnerável a spans duplicados em `ErrorFlowAnalyzer`.

---

### UBUG-11 — Contrato de callbacks nulos no pacote base `[AGY: BUG-08 | Codex: D02]`
- **Prioridade:** P3 (Documentar nesta atualização) · **Evidência:** Reproduzido
- **Localização:** `src/FlowOnRails/Operations/*.cs`, `LinqExtensions.cs` e `src/FlowOnRails/Extensions/Tasks/*.cs`
- **Consenso:** Documentar agora o comportamento existente (avaliação apenas no caminho ativo), evitando uma alteração transversal apressada nos wrappers `async` sem antes fechar a semântica entre validação síncrona pré-`Task` vs pós-`await`.

---

### UBUG-12 — Dependência de sockets TCP reais / `HTTP_PROXY` nos testes de integração ASP.NET Core `[AGY: BUG-10 | Codex: Validação]`
- **Prioridade:** P3 (Baixa-Média) · **Evidência:** Reproduzido por ambas as análises
- **Localização:** [ResultIntegrationTests.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/tests/FlowOnRails.AspNetCore.Tests/ResultIntegrationTests.cs#L147-L188), [GeneratedCatalogTests.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/tests/FlowOnRails.AspNetCore.Tests/GeneratedCatalogTests.cs#L26-L69) e `tests/packaging/AspNetCoreConsumer`
- **Detalhes:** `UseUrls("http://127.0.0.1:0")` + `new HttpClient()` falha em ambientes sem permissão de socket (`SocketException 13`) ou com `HTTP_PROXY` ativo (`400 Bad Request`). Migrar testes de integração para `UseTestServer()` (`Microsoft.AspNetCore.TestHost`).

---

## 2. Arquitetura, Escala e Empacotamento (`UARCH-01` a `UARCH-07`)

### UARCH-01 — Invalidação ampla e trabalho desnecessário no `ErrorFlowGenerator` `[AGY: ARCH-01 | Codex: R03]`
- **Prioridade:** P2 (Onda 2 para gate desligado; benchmark antes de cache profundo) · **Evidência:** Inspeção / Risco Fundamentado
- **Localização:** [ErrorFlowGenerator.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analyzers/ErrorFlowGenerator.cs#L14-L80)
- **Diagnóstico e Consenso:**
  1. **Aprovado para Onda 2:** Postergar a resolução semântica (`GetDeclaredSymbol`) até depois da verificação de `FlowOnRailsEnableFlowAnalysis == true`, eliminando todo trabalho semântico quando a análise está desligada.
  2. **Cautela crítica acordada sobre `RegisterImplementationSourceOutput`:** **Não** trocar cegamente `RegisterSourceOutput` por `RegisterImplementationSourceOutput`, pois hosts de IDE e compilações `-refonly` (reference assemblies) podem omitir implementation outputs no produtor, fazendo projetos consumidores perderem `[assembly: FlowAnalysisSummaryAttribute]`.
  3. Reestruturações maiores de invalidação incremental devem ser precedidas de instrumentação de etapas e benchmarks (`UIDEA-06`).

---

### UARCH-02 — Política de versão e empacotamento de `FlowOnRails.Analysis.dll` `[AGY: ARCH-02 | Codex: P01]`
- **Prioridade:** P1/P2 · **Evidência:** Risco Fundamentado de Distribuição
- **Localização:** [FlowOnRails.csproj](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails/FlowOnRails.csproj#L35-L43), [FlowOnRails.AspNetCore.csproj](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.AspNetCore/FlowOnRails.AspNetCore.csproj#L26-L34), [verify-packages.py](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/scripts/verify-packages.py#L65-L66) e [cd.yml](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/.github/workflows/cd.yml#L34-L74)
- **Diagnóstico combinado:** Os três pacotes embarcam `FlowOnRails.Analysis.dll`, mas têm ciclos de release separados por tag e `FlowOnRails.AspNetCore` declara dependência aberta (`FlowOnRails >= 0.4.0`). Uma release isolada de `FlowOnRails 0.4.1`/`0.5.0` entregará duas versões diferentes de `FlowOnRails.Analysis.dll` em `analyzers/dotnet/cs` para consumidores ASP.NET Core. É necessário definir a política de compatibilidade/distribuição e testar combinações cruzadas (antiga/nova) no verificador de pacotes.

---

### UARCH-03 — Decomposição em fases do `EndpointMappingAnalyzer` e unificação/teste diferencial de `Visibility` `[AGY: ARCH-04 | Codex: R01 + R02]`
- **Prioridade:** P2 · **Evidência:** Inspeção / Risco Fundamentado
- **Localização:** [EndpointMappingAnalyzer.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.AspNetCore.Generators/EndpointMappingAnalyzer.cs) e `src/FlowOnRails.AspNetCore/Visibility/`
- **Diagnóstico combinado:**
  1. Separar `Inspection` (1.162 linhas) em fases testáveis: (a) leitor semântico normalizado por `IOperation`, (b) modelo imutável de aplicação/rotas, (c) resolvedor puro de regras e (d) cobertura via `AnalyzeExpressions` + emissão de diagnósticos.
  2. Avaliar impacto de `CompilationEnd` na experiência de edição no Visual Studio.
  3. Criar suíte diferencial comparando decisões de `ErrorPolicy` (runtime) e do analisador sobre os mesmos cenários (corrigindo também `.OrderBy(rule => rule.Selection.Range)` que hoje depende da ordem implícita do enum), avaliando em seguida source-sharing do algoritmo puro de resolução.

---

### UARCH-04 — Catálogo explícito de operadores reconhecidos pelo motor (`MethodFlowAnalysis`) `[AGY: ARCH-03 | Codex: OCP]`
- **Prioridade:** P2 · **Evidência:** Inspeção
- **Localização:** [LibrarySymbols.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/LibrarySymbols.cs#L92-L96), [MethodFlowAnalysis.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/MethodFlowAnalysis.cs#L251-L276) e [MethodFlowAnalysis.RailOperations.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/MethodFlowAnalysis.RailOperations.cs)
- **Diagnóstico combinado:** Substituir inferência implícita por sufixo de string (`Name.EndsWith("Async")` + `Substring`) por uma tabela/catálogo interno explícito e auditável de operadores reconhecidos (com testes de completude contra a superfície pública de `FlowOnRails`), sem abrir plugins públicos arbitrários que enfraqueçam as invariantes do interpretador, e permitindo que métodos normais não-operadores (`Equals`, `ToString`, extensões de usuário) sigam o fluxo padrão sem erro espúrio.

---

### UARCH-05 — Orçamentos globais, reuso de análises por corpo e `CancellationToken` `[Codex: R04]`
- **Prioridade:** P2 · **Evidência:** Risco Fundamentado
- **Localização:** [ErrorFlowAnalyzer.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analyzers/ErrorFlowAnalyzer.cs#L69-L83), [FlowQueries.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/FlowQueries.cs#L68-L71) e [EndpointMappingAnalyzer.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.AspNetCore.Generators/EndpointMappingAnalyzer.cs#L143-L145)
- **Detalhes:** Agrupar consultas de múltiplos `switch`es do mesmo corpo em uma única análise, indexar rotas de controllers uma única vez (em vez de recomputar por conversão), propagar `CancellationToken` em todas as consultas `GetSymbolInfo`/`GetOperation`/`GetTypeInfo`, proteger `RouteScopes` contra ciclos de aliases e centralizar constantes nomeadas para os orçamentos (`4096`, `32`, `256`, `16`, `128`).

---

### UARCH-06 — Apresentação multi-linha em `Diagnostic` (`FORFLOW001` / `FORFLOW002`) `[AGY: ARCH-05]`
- **Prioridade:** P3 · **Evidência:** Inspeção
- **Localização:** [ErrorFlowMessage.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analyzers/ErrorFlowMessage.cs#L61-L109)
- **Detalhes:** Quebras de linha `\n\n` degradam grades de linha única (Error List do VS) e logs de build; considerar resumo de primeira linha autoexplicativo ou opção `.editorconfig` para formato compacto.

---

### UARCH-07 — Assimetria entre `WriteHttpAsync` (`IProblemDetailsService`) e `WriteMvcAsync` (`ObjectResult`) `[AGY: ARCH-06]`
- **Prioridade:** P3 · **Evidência:** Inspeção
- **Localização:** [FailureResponse.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.AspNetCore/Translation/Integration/FailureResponse.cs#L24-L63)
- **Detalhes:** Documentar claramente (ou alinhar quando aplicável) o fato de `WriteMvcAsync` usar formatadores MVC via `ObjectResult` sem passar por `IProblemDetailsService`/`IProblemDetailsWriter`.

---

## 3. Padronização de API e Lacunas (`UAPI-01` a `UAPI-05`)

### UAPI-01 — Nulabilidade assimétrica em `Match` e `MatchAsync` `[AGY: API-04 | Codex: A01]`
- **Prioridade:** P2 · **Evidência:** Reproduzido
- **Localização:** [Operations/Rail.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails/Operations/Rail.cs#L155), [Operations/RailFor.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails/Operations/RailFor.cs#L141) e os quatro arquivos em `src/FlowOnRails/Extensions/Tasks/`
- **Proposta:** Remover `where TNext : notnull` de `RailFor<T>.Match` e dos quatro `MatchAsync` para igualar `Rail.Match` e permitir extrações `T?` sem warning/erro `CS8714`, mantendo `notnull` nas operações que constroem `RailFor<T>`.

---

### UAPI-02 — Matriz de operações assíncronas e `MatchAsync` com callbacks aguardáveis `[AGY: API-01 | Codex: A02]`
- **Prioridade:** P2 · **Evidência:** Inspeção
- **Localização:** `src/FlowOnRails/Extensions/Tasks/*.cs` e [Base/Rail.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails/Base/Rail.cs#L101-L119)
- **Proposta:** Publicar matriz oficial *Operação × Origem × Callback × Retorno*; adicionar `MatchAsync` que aguarde a alternativa escolhida (evitando inferência acidental `Task<Task<R>>`); avaliar sobrecargas síncronas para `BindAsync`/`RecoverAsync`/`RecoverWithAsync`/`TapIfAsync`, predicados async em `EnsureAsync`, `BindValueTaskAsync` em `Task<Rail>` e fábricas `ValueTask` — validando ausência de ambiguidade para `async` lambdas.

---

### UAPI-03 — Ponte Síncrono → Assíncrono e Adaptadores HTTP Async `[AGY: API-02 + API-03]`
- **Prioridade:** P2/P3 · **Evidência:** Inspeção
- **Localização:** `src/FlowOnRails/Operations/*.cs` e [RailResultExtensions.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.AspNetCore/Translation/Integration/RailResultExtensions.cs#L7-L62)
- **Proposta:** Avaliar métodos `*Async` de entrada diretamente em `Rail`/`RailFor<T>` (evitando `Task.FromResult(rail).BindAsync(...)`) e `ToHttpResultAsync` / `ToActionResultAsync` em `RailResultExtensions` (registrados também em `EndpointMappingAnalyzer.IsConverter`).

---

### UAPI-04 — Suporte a `Rail` sem valor em LINQ Query Syntax e `LinqExtensions` `[AGY: API-05]`
- **Prioridade:** P3 · **Evidência:** Inspeção
- **Localização:** [Syntax/RailFor.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails/Syntax/RailFor.cs#L14-L30) e [LinqExtensions.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails/Extensions/Linq/LinqExtensions.cs#L10-L90)
- **Proposta:** Adicionar sobrecargas `SelectMany` envolvendo `Rail` sem valor e extensões `IEnumerable<Rail>.Combine()`, `Partition()` e `SelectErrors()`.

---

### UAPI-05 — Refinamentos de superfície pública (`Discover`, `ToString()`, Builders, Nomes e `[ResultsWith]`) `[AGY: API-06 | Codex: A03]`
- **Prioridade:** P3 · **Evidência:** Inspeção
- **Localização:** [TranslationBuilder.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.AspNetCore/Translation/Configuration/TranslationBuilder.cs#L15-L28), [ProblemBuilder.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.AspNetCore/Translation/Configuration/ProblemBuilder.cs#L74), [ResultsWithAttribute.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails/Analysis/ResultsWithAttribute.cs#L7)
- **Proposta:**
  1. Consenso para esta atualização: manter a assinatura de `TranslationBuilder.Discover` corrigindo sua documentação; avaliar depois catálogo consultável real vs remoção em preview.
  2. Implementar `ToString()` descritivo e seguro para `default` em `Rail` e `RailFor<TValue>`.
  3. Adicionar sobrecargas `ProblemBuilder<TError>.Extensions(Action<TError, HttpContext, IDictionary<string, object?>>)` e `Instance(Func<TError, string?>)` + retorno fluente (`this`) nos builders.
  4. Uniformizar nomes de parâmetros/type parameters (`tap` vs `action`, `TResult` vs `TNext` vs `TOut`) e permitir `[ResultsWith]` em propriedades/indexadores (`AttributeTargets.Method | AttributeTargets.Property`).

---

## 4. Code Smells, Estilo, Testes e Documentação (`USMELL`, `USTYLE`, `UDOC`)

### USMELL-01 — Repetição `Task`/`ValueTask` e `ResultsWithAttribute` `[AGY: SMELL-01 | Codex: S02]`
- **Prioridade:** P3 · **Localização:** `src/FlowOnRails/Extensions/Tasks/*.cs`, [ResultsWithAttribute.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails/Analysis/ResultsWithAttribute.cs) e [ResultsWithCodeFixProvider.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.CodeFixes/ResultsWithCodeFixProvider.cs#L124-L135)
- **Proposta:** Preservar famílias separadas legíveis sem criar abstração genérica obscura, porém protegidas por baseline declarativo da API pública (`R06`), eliminando closures desnecessárias `() => next` nos métodos `*Async` e emitindo `[ResultsWith<E1, E2, ...>]` agrupado no CodeFix.

---

### USMELL-02 — Clareza de intenção (`_ = next.IsSuccess`), estado mutável e código morto `[AGY: SMELL-02 + SMELL-03 | Codex: S02]`
- **Prioridade:** P3 · **Localização:** `src/FlowOnRails/Operations/*.cs`, [MethodBodyResolver.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/MethodBodyResolver.cs#L60-L74) e [MethodFlowAnalysis.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/MethodFlowAnalysis.cs#L169-L208)
- **Proposta:** Substituir `_ = next.IsSuccess` por helper interno com nome explícito (`EnsureInitialized`), remover ramos inalcançáveis de `PropertyDeclarationSyntax`/`IndexerDeclarationSyntax` em `MethodBodyResolver`, explicitar conversão em `Rail.Check<TChecked>` e encapsular o isolamento de `Limitations` em `AnalysisSession`.

---

### USMELL-03 — Especificação do domínio abstrato/protocolo binário e testes de equivalência de fronteiras `[AGY: SMELL-04 | Codex: R05 + R06]`
- **Prioridade:** P2 · **Localização:** [FlowValue.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/FlowValue.cs), [SummaryCodec.cs](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails.Analysis/Internal/SummaryCodec.cs) e `tests/`
- **Proposta:** Documentar formalmente o látice (`Bottom` vs desconhecido vs `Other`, ordem parcial, `Join`, composição de `ParameterProjection`) e os schemas 1–3 do codec binário; adicionar suíte de equivalência entre fronteiras (Fonte vs PE vs `CompilationReference`, posicional vs nomeado, método vs função local vs lambda, e baseline declarativo de assinaturas públicas).

---

### USTYLE-01 — `.editorconfig`, `Directory.Build.props`, `AnalyzerReleases` e cobertura de CI `[AGY: STYLE-01..03 | Codex: S01]`
- **Prioridade:** P3 · **Localização:** [.editorconfig](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/.editorconfig), [FlowOnRails.csproj](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/src/FlowOnRails/FlowOnRails.csproj), `AnalyzerReleases.Unshipped.md` e [ci.yml](file:///home/julio/Documentos/Programming/csharp/My_Projects/Results/.github/workflows/ci.yml)
- **Proposta:** Alinhar `.editorconfig` ao estilo adotado (`var`, chaves, posição de `using`), evitar `if (...) return/await` na mesma linha nos arquivos tocados (sem reformatação global cega), introduzir `Directory.Build.props` raiz (uniformizando `TreatWarningsAsErrors`), registrar `AnalyzerReleases.Shipped.md`, habilitar `EnforceExtendedAnalyzerRules` no generator HTTP e incluir branches `release/*` em `ci.yml`.

---

### UDOC-01 — Contrato atual vs histórico, idioma, `.slnx` e precisão de XML docs `[AGY: DOC-01..03 | Codex: D01 + D02]`
- **Prioridade:** P2/P3 · **Localização:** `README.md`, `docs/`, `CHANGELOG.md`, `FlowOnRails.slnx` e comentários `///`
- **Proposta:** Separar notas históricas (`0.2.0`/`0.3.0`) do contrato vigente (`0.4.0`/`0.2.0`), remover frases dependentes de contexto de conversa (`Analyzers/README.md`), padronizar links de branch e idioma, atualizar `FlowOnRails.slnx` e corrigir XML docs (`RailFor<T>.Match`, wrappers async e diferença de validação de `Instance`).

---

## 5. Catálogo Unificado de Ideias de Novas Funcionalidades e Projetos (`UIDEA-01` a `UIDEA-17`)

### 5.1 Biblioteca Core e Qualidade Interna
#### UIDEA-01 — `MatchAsync` aguardável e utilitários de fronteira `[AGY: IDEA-03 | Codex: F01]`
`MatchAsync` aguardando a alternativa selecionada + helpers `EnsureNotNull`, `FailIf`, `ValueOr` e `Switch` void.

#### UIDEA-02 — Validação acumulativa separada `[AGY: IDEA-01 | Codex: F04]`
Coleta de múltiplos erros independentes (`CombineAll` / `ValidationErrors`) sem alterar o `Bind` *fail-fast*, integrada ao motor de análise.

#### UIDEA-03 — `Rail.Combine` / `Zip` heterogêneo para tuplas `[AGY: IDEA-02]`
Combinação tipada `(T1, T2, ...)` síncrona e paralela (`WhenAll`) preservando semântica de falha.

#### UIDEA-04 — `Traverse` e sequências assíncronas (`IAsyncEnumerable`) `[AGY: IDEA-04 | Codex: F03]`
Processamento sob demanda com parada no primeiro erro, cancelamento e descarte determinístico do enumerador.

#### UIDEA-05 — Laboratório de robustez e fuzzing diferencial dos analisadores `[Codex: F07]`
Corpus de sintaxes C#, mutações de metadados e comparação Fonte/PE/`CompilationReference` com tolerância zero a `AD0001`.

#### UIDEA-06 — Benchmarks de runtime e análise `[Codex: F08]`
Suíte `BenchmarkDotNet` medindo alocações `Task`/`ValueTask` e custo frio/incremental de análise antes de reestruturações de performance.

#### UIDEA-07 — Catálogo de exemplos compiláveis por domínio `[Codex: F09]`
Exemplos curtos cobrindo validação, persistência, Minimal API e MVC.

### 5.2 Analisadores e Produtividade no Editor
#### UIDEA-08 — Analisador *MustUseResult* para `Rail` ignorado (`FORFLOW004`) `[AGY: IDEA-05]`
Warning leve (ativo mesmo sem análise interprocedural) quando o retorno `Rail`/`RailFor<T>` é descartado sem observação.

#### UIDEA-09 — Diagnósticos de uso perigoso de `async` `[Codex: F02]`
Avisar quando `Map` embrulha acidentalmente um `Task` (`RailFor<Task<T>>`) ou `Tap(Action)` descarta uma tarefa não aguardada.

#### UIDEA-10 — Warning dedicado para `default(Rail)` / `MayBeInvalid` (`FORFLOW005`) `[AGY: IDEA-06]`
Promover `MayBeInvalid` já calculado pelo motor para Warning de compilação.

#### UIDEA-11 — Diagnóstico opt-in para contrato `[ResultsWith]` defasado `[AGY: IDEA-07]`
Avisar quando uma implementação retorna erro acessível ausente do `[ResultsWith]` da interface.

#### UIDEA-12 — CodeFix gerador de `[HttpProblem]` a partir de `FORHTTP009` `[AGY: IDEA-08]`
Ação de editor que cria o método de mapeamento faltante diretamente na classe parcial do catálogo HTTP.

#### UIDEA-13 — Explicação da origem/proveniência dos erros `[Codex: F05]`
Grafo opcional navegando de cada erro reportado até a chamada, ramo ou resumo que o introduziu.

### 5.3 Novos Pacotes e Projetos Satélites
#### UIDEA-14 — `FlowOnRails.OpenApi` `[AGY: IDEA-09 | Codex: F06]`
Geração estática de respostas `ProblemDetails` 4xx/5xx e schemas para OpenAPI (.NET 10) respeitando visibilidade e sem executar callbacks de runtime.

#### UIDEA-15 — `FlowOnRails.Observability` `[AGY: IDEA-11 | Codex: F10]`
Extensões opt-in para `Activity` / `Meter` (OpenTelemetry) e logging estruturado sem custo de exceções nem exposição de dados sensíveis.

#### UIDEA-16 — `FlowOnRails.Testing` `[AGY: IDEA-10]`
Asserções fluentes (`ShouldSucceed`, `ShouldFailWith<T>`) e verificador automatizado de cobertura de `ErrorPolicy` / `ProblemTranslator`.

#### UIDEA-17 — `FlowOnRails.Resilience`, `FlowOnRails.Validation` e Extensão de IDE `[AGY: IDEA-12..14]`
Integração tipada com `Microsoft.Extensions.Resilience` / Polly v8, adaptadores FluentValidation/DataAnnotations para `HttpValidationProblemDetails`, e CodeLens/Hover rico em VS Code / Visual Studio.

---

## 6. Plano Conjunto Consensuado para a Atualização (Antigravity + Codex)

> [!NOTE]
> **Regra transversal acordada:** Testes de regressão e atualização da documentação do comportamento alterado **acompanham cada correção em sua própria onda**; a Onda 4 concentra apenas a consolidação final e validação de release, não adia testes ou documentação.

| Onda | Foco Principal | Escopo Acordado e Cautelas |
| :--- | :--- | :--- |
| **Onda 1 — Estabilidade Imediata (P1)** | Eliminar crashes (`AD0001` / exceções não tratadas) e resumos falsos | **`UBUG-01`** (separar bloco do corpo de inicializadores sem fundir CFGs); **`UBUG-02` / `B01`** (validar assembly e `ContainsSyntaxTree` em `ReadEndpoint`/`ContainsConverter`, mantendo endpoints independentes); **`UBUG-03` / `B02`** (validar/normalizar `ParameterOutputs` antes de `SummaryCodec.Join`, mantendo contrato aberto com `MetadataInvalid`). |
| **Onda 2 — Precisão, Cobertura no Editor e Otimizações Seguras (P2 Prioritário)** | Fechar lacunas reais em LINQ, padrões, switches locais, Minimal APIs e generators | **`UBUG-04`** (LINQ `ITranslatedQueryOperation` + `Select`/`SelectMany`); **`UBUG-05`** (`BindPattern` apenas para o objeto inteiro em recursivos e `and`/`or` válidos, sem propagar para subpadrões de propriedade); **`UBUG-07` / `B04`** (`ErrorsAt` no corpo envolvente real); **`UBUG-08` / `B03`** (`IArgumentOperation.Parameter`, braços reais de retorno `switch`/`?:` separados de condição/guard, e `RequireCors`/`RequireRateLimiting` sem generalizar `AddEndpointFilter`; catálogos externos mantêm `FORHTTP010` salvo protocolo explícito de metadados); **`UARCH-01` parcial + `UBUG-09` + `UBUG-10`** (gate pré-semântico quando desligado mantendo `RegisterSourceOutput`, diagnósticos estruturalmente equatáveis em `ProblemGenerator` e `Equals`/interfaces seladas). |
| **Onda 3 — Contratos de API, Política de Pacotes e Modularização (P2)** | Uniformizar assinaturas, definir compatibilidade de versões e extrair fases puras | **`UARCH-02` / `P01`** (definir política e testar versões cruzadas de `FlowOnRails.Analysis.dll` antes da release); **`UAPI-01` / `A01` + Baseline `R06`** (retorno anulável em `RailFor<T>.Match` e nos 4 `MatchAsync`, baseline declarativo da API pública e matriz async `UAPI-02`); manter assinatura de `Discover` corrigindo doc (`UAPI-05`), documentar callbacks nulos (`UBUG-11`) e submeter `UBUG-06` (`Equals`/`GetHashCode` em `default`, hoje exigido por `RailStateTests.cs:24`) à decisão do autor; **`UARCH-03` / `04` / `05`** (fases de `EndpointMappingAnalyzer`, suíte diferencial `Visibility`, catálogo interno de operadores e `CancellationToken`/orçamentos). |
| **Onda 4 — Infraestrutura, Consolidação e Preparação de Release (P3)** | Determinismo de testes, especificação formal e fechamento de versão | **`UBUG-12`** (`TestServer` para testes HTTP sem dependência de sockets/proxy); **`USMELL-02` / `03`** (nota concentrada de invariantes do látice e protocolo binário, helper `EnsureInitialized` e limpeza de código morto); **`USTYLE-01` / `UDOC-01`** (`Directory.Build.props`, `.editorconfig` nos arquivos tocados, `AnalyzerReleases.Shipped.md`, `ci.yml` em `release/*`, alinhamento final de READMEs/CHANGELOG e validação Release .NET 10/.NET 11/pacotes). |
