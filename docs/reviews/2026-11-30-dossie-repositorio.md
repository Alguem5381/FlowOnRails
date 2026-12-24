# Dossiê de análise do FlowOnRails

Revisão de 30 de novembro de 2026, voltada à preparação da próxima atualização. O runtime tem uma base de testes consistente; os problemas mais urgentes encontrados estão nas fronteiras dos analisadores, especialmente entre compilações, leitura de metadados e descoberta sintática de endpoints. Recomenda-se corrigir essas fronteiras antes de ampliar a interpretação de C# ou acrescentar novos satélites.

[Resumo para leitura rápida](2026-11-30-resumo-repositorio.md) · [Reproduções executáveis](2026-11-30-evidencias/Program.cs) · [Saída das reproduções](2026-11-30-evidencias/resultado.txt)

## Escopo e critérios

Base: commit `eee7cf84f9bd3cb1b201dca39ad96ad862837f9b`, branch `release/0.4.0`, acrescida do estado local observado. Versões declaradas: FlowOnRails e FlowOnRails.Analysis 0.4.0; FlowOnRails.AspNetCore 0.2.0. A existência dessas versões no projeto não comprova publicação no NuGet.

O escopo inclui os seis projetos de produção, as cinco suítes de testes, os exemplos, configuração da solução, scripts de empacotamento, workflows e documentação. A leitura aprofundada concentrou-se no interpretador, metadados, analisador HTTP, gerador de projeções, code fixes e contratos públicos. Nos testes e documentos, a inspeção foi dirigida por contrato e por cenários de fronteira; não é uma prova formal de correção de cada caminho possível.

Havia alterações preexistentes em `samples/FlowOnRails.AspNetCore.Sample/Program.cs`, `docs/plans/` e `docs/reviews/aspnetcore-visibility.md`. Elas foram preservadas. O relatório não modifica a implementação, não realiza commits e não inicia uma segunda revisão por outros agentes.

**Classificação da evidência:** reproduzido significa que um cenário executado mostrou o comportamento; inspeção significa que a conclusão deriva do código; risco significa que o impacto ainda precisa ser medido ou reproduzido. Uma limitação documentada não é automaticamente um bug.

**Prioridades:** P1 deve preceder a próxima atualização funcional; P2 merece uma tarefa planejada; P3 é melhoria localizada. Não foi confirmado um problema P0. Prioridade considera o efeito no desenvolvimento e na confiança dos diagnósticos, não uma classificação de vulnerabilidade.

## Visão da arquitetura

| Componente | Papel | Avaliação |
|---|---|---|
| FlowOnRails | Estados, operações, LINQ, Task e ValueTask | Pequeno e com boa cobertura comportamental; há assimetrias de API e estilo |
| FlowOnRails.Analysis | Domínio abstrato, CFG, chamadas, resumos e API Roslyn | Separação útil; complexidade exige invariantes, testes diferenciais e limites explícitos |
| FlowOnRails.Analyzers | Diagnósticos e exportação de metadados | Camada relativamente pequena; geração ainda trabalha sobre a compilação agregada |
| FlowOnRails.CodeFixes | Edição de contratos e switches | Boa cautela com visibilidade e ausência de Fix All; consulta antiga diverge da API de expressões |
| FlowOnRails.AspNetCore | Visibilidade, tradução e execução HTTP/MVC | Separação de responsabilidades e snapshots imutáveis são pontos fortes |
| FlowOnRails.AspNetCore.Generators | Projeções e verificação estática HTTP | Gerador e analisador têm necessidades diferentes; o analisador concentra responsabilidades demais |

```mermaid
flowchart LR
    Runtime[FlowOnRails runtime]
    Engine[FlowOnRails.Analysis]
    Hints[Diagnósticos e gerador de resumos] --> Engine
    Fixes[Code fixes] --> Engine
    HttpTools[Gerador e analisador HTTP] --> Engine
    HttpRuntime[FlowOnRails.AspNetCore] --> Runtime
    Engine -. reconhece símbolos .-> Runtime
    HttpTools -. modela política .-> HttpRuntime
```

A seta pontilhada entre motor e runtime é reconhecimento de símbolos, não dependência de execução da DLL. Os pacotes transportam as ferramentas como assets de analyzer. Essa distinção deve ser preservada.

## Inventário dos achados

| ID | Prioridade | Evidência | Tema |
|---|---|---|---|
| [B01](#b01) | P1 | Reproduzido | Analisador HTTP lança AD0001 com árvore de outra compilação |
| [B02](#b02) | P1 | Reproduzido | Metadados inconsistentes escapam como IndexOutOfRangeException |
| [B03](#b03) | P2 | Reproduzido | Argumentos nomeados reordenados retiram a verificação HTTP |
| [B04](#b04) | P2 | Reproduzido | Switch em função local perde a sugestão de casos |
| [A01](#a01) | P2 | Reproduzido | Restrições de nulabilidade de Match são assimétricas |
| [A02](#a02) | P2 | Inspeção | Matriz async incompleta e MatchAsync sem callback aguardado |
| [A03](#a03) | P3 | Inspeção | Discover expõe uma operação sem efeito observável de tradução |
| [R01](#r01) | P2 | Inspeção | Analisador HTTP concentra descoberta, configuração e resolução |
| [R02](#r02) | P2 | Risco fundamentado | Semântica de política duplicada entre runtime e analisador |
| [R03](#r03) | P2 | Risco fundamentado | Invalidação ampla na geração de resumos |
| [R04](#r04) | P2 | Risco fundamentado | Custos de varredura e cancelamento sem orçamento global |
| [R05](#r05) | P2 | Inspeção | Formato binário e invariantes carecem de especificação concentrada |
| [R06](#r06) | P2 | Inspeção | Testes precisam cobrir equivalência entre fronteiras e API pública |
| [D01](#d01) | P2 | Inspeção | Documentação mistura contrato atual e preparação histórica |
| [D02](#d02) | P3 | Inspeção | XML e documentação não explicam uniformemente contratos de borda |
| [S01](#s01) | P3 | Inspeção | Estilo local e EditorConfig divergem das preferências atuais |
| [S02](#s02) | P3 | Inspeção | Validação por leitura de propriedade esconde intenção |
| [P01](#p01) | P2 | Risco fundamentado | Compatibilidade entre versões dos pacotes depende de DLL compartilhada |

<a id="b01"></a>
## B01 Analisador HTTP acessa uma árvore de outra compilação

**P1 · bug reproduzido.** Em `ReadEndpoint`, a existência de `DeclaringSyntaxReferences` é tratada como permissão para obter um modelo semântico na compilação consumidora. Uma referência entre projetos pode fornecer o símbolo e a árvore do produtor por `CompilationReference`; a árvore continua pertencendo ao produtor.

Fonte: [EndpointMappingAnalyzer.cs, linha 484](../../src/FlowOnRails.AspNetCore.Generators/EndpointMappingAnalyzer.cs#L484). O mesmo pressuposto aparece em `ContainsConverter`, que também deve receber proteção.

Reprodução: compilar `Handler.Read`, que retorna `IResult` usando `ToHttpResult`, em uma compilação A; criar B com `A.ToMetadataReference()`; registrar `app.MapGet("/", Handler.Read)` e executar `EndpointMappingAnalyzer` em B. Os fontes compilam. O analisador emite **AD0001**, com `ArgumentException: SyntaxTree is not part of the compilation`, na linha 484.

**Impacto:** a execução do analisador HTTP naquela compilação é interrompida; outros endpoints podem deixar de ser verificados. É particularmente relevante para consumidores Roslyn e cenários de IDE que exponham referências de projeto dessa forma. A reprodução não depende de uma instalação específica de IDE.

**Correção proposta:** validar identidade da assembly e `ContainsSyntaxTree` antes de abrir corpos. Para um handler HTTP externo cujo corpo não pode ser consultado, emitir `FORHTTP010` e continuar analisando os demais endpoints. Não interpretar resumos de retorno Rail como se descrevessem automaticamente um corpo externo que retorna `IResult`.

**Critério de aceite:** cenários equivalentes com referência PE e `CompilationReference` não lançam AD0001; um endpoint local independente continua recebendo `FORHTTP009`; cobrir também helpers externos em `ContainsConverter`.

<a id="b02"></a>
## B02 Resumos com saídas incompatíveis provocam exceção não tratada

**P1 · bug reproduzido.** O decoder aceita `ParameterOutputs` com comprimento zero ou com o número de parâmetros. Porém `Join` percorre as saídas da primeira alternativa e indexa as da segunda sem compatibilizar os comprimentos.

Fontes: [SummaryCodec.cs, linha 145](../../src/FlowOnRails.Analysis/Internal/SummaryCodec.cs#L145), [SummaryCodec.cs, linha 168](../../src/FlowOnRails.Analysis/Internal/SummaryCodec.cs#L168) e [MetadataSummaries.cs, linha 90](../../src/FlowOnRails.Analysis/Internal/MetadataSummaries.cs#L90).

A reprodução constrói metadados de schema 3 para `Rail Read(bool)`, com duas alternativas compatíveis com uma entrada booleana desconhecida: a primeira contém uma saída, a segunda nenhuma. `AnalyzeMethod` lança **IndexOutOfRangeException**, em vez de devolver contrato aberto com `MetadataInvalid`. A exceção está fora do filtro de erros de decodificação.

**Impacto:** uma dependência com metadados inconsistentes pode derrubar a consulta pública e gerar AD0001 em consumidores. O produtor atual normalmente gera saídas uniformes; a reprodução utiliza payload construído especificamente para testar a promessa de tolerância a metadados inválidos. Não há evidência de que esse payload seja produzido espontaneamente hoje.

**Correção proposta:** definir uma representação canônica para saídas ausentes e validar todas as alternativas antes do join. Se zero representar informação indisponível, convertê-lo em saídas desconhecidas apropriadas; se não for válido naquele contexto, rejeitar com `InvalidDataException`. Apenas ampliar o catch esconderia a inconsistência sem resolver sua semântica.

**Critério de aceite:** comprimentos 0/N e N/0, variantes selecionadas e não selecionadas, schemas antigos e valores truncados nunca escapam como exceção de índice; metadados inválidos preservam contrato aberto e motivo estruturado.

<a id="b03"></a>
## B03 Reordenar argumentos nomeados altera a cobertura HTTP

**P2 · bug de reconhecimento reproduzido.** O analisador escolhe o último argumento sintático de `MapGet` como handler. C# permite argumentos nomeados em outra ordem:

```csharp
app.MapGet(
    handler: () => Rail.Fail(new E()).ToHttpResult(() => Results.Ok()),
    pattern: "/");
```

Com visibilidade `TranslateEachType` para E e sem mapa de E, a forma posicional gera `FORHTTP009`. A forma acima gera somente `FORHTTP010` por corpo indisponível. O programa continua válido e mantém o mesmo comportamento em execução.

Fontes: [EndpointMappingAnalyzer.cs, linha 474](../../src/FlowOnRails.AspNetCore.Generators/EndpointMappingAnalyzer.cs#L474) e [EndpointMappingAnalyzer.cs, linha 1085](../../src/FlowOnRails.AspNetCore.Generators/EndpointMappingAnalyzer.cs#L1085). A leitura do status em `ReadTranslations` também usa índice sintático; merece o mesmo tratamento, embora não tenha sido a reprodução usada aqui.

**Correção proposta:** normalizar argumentos por `IArgumentOperation.Parameter`, incluindo receptor, handler, callback e status. A consulta do receptor já usa operações em outra parte desse arquivo; aplicar o mesmo princípio aos demais argumentos.

**Critério de aceite:** formas posicionais, nomeadas e chamadas estáticas de extensões com a mesma vinculação semântica produzem cobertura equivalente. Não exigir que a posição textual represente o papel do parâmetro.

<a id="b04"></a>
## B04 Switch em função local não recebe casos conhecidos

**P2 · lacuna funcional reproduzida.** `FlowQueries.ErrorsAt` procura primeiro o ancestral `BaseMethodDeclarationSyntax`. Para um switch dentro de uma função local, isso seleciona o método externo. O sink de observação não atravessa automaticamente os frames das funções aninhadas.

Fonte: [FlowQueries.cs, linha 39](../../src/FlowOnRails.Analysis/Internal/FlowQueries.cs#L39).

Reprodução: `Error e = new E(); return e switch { _ => 0 };` dentro de um método comum retorna E como caso ausente. Mover esse mesmo trecho para uma função local não invocada retorna lista vazia. A reprodução chama por reflexão a consulta interna que alimenta `FORFLOW003`; não é um teste visual da IDE.

**Impacto:** a ação de completar casos depende da localização do código mesmo quando o erro é conhecido dentro do próprio corpo. A API pública de expressões já aceita funções locais e anônimas, mas esse caminho interno não usa a mesma seleção de corpo.

**Correção proposta:** selecionar o símbolo executável realmente envolvente e consultar `AnalyzeExpressions`, ou extrair um resolvedor compartilhado de corpo e ponto. Não analisar a função como se tivesse sido executada pelo método externo.

**Critério de aceite:** método, função local e lambda com o mesmo erro local fornecem os mesmos casos; capturas desconhecidas continuam conservadoras; a sugestão preserva fallbacks e produz código compilável.

<a id="a01"></a>
## A01 Match restringe resultados anuláveis de maneira diferente

**P2 · inconsistência reproduzida.** `Rail.Match<TNext>` não exige `notnull`; `RailFor<T>.Match<TNext>` e os quatro `MatchAsync` exigem. Match retorna o valor diretamente, sem criar um rail de sucesso que precisaria impor a invariável de valor não nulo.

Fontes: [Rail.cs, linha 155](../../src/FlowOnRails/Operations/Rail.cs#L155), [RailFor.cs, linha 141](../../src/FlowOnRails/Operations/RailFor.cs#L141) e [TaskOfTExtensions.cs, linha 88](../../src/FlowOnRails/Extensions/Tasks/TaskOfTExtensions.cs#L88).

Na reprodução, `Rail.Ok().Match<string?>(() => null, _ => null)` compila sem CS8714; o equivalente sobre `Rail.Ok(1)` gera **CS8714**. Com warnings tratados como erros, a mesma operação de extração passa em uma forma e falha na outra.

**Proposta:** permitir resultados anuláveis de Match em todas as formas, mantendo `notnull` nas operações que constroem um rail com valor. Se a intenção for proibir null, uniformizar e documentar essa decisão, considerando a alteração de contrato.

**Aceite:** matriz de compilação com `string`, `string?`, tipos valor e retornos aguardáveis nas seis superfícies; nenhuma mudança nas invariantes de `RailFor<T>`.

<a id="a02"></a>
## A02 A superfície async precisa de uma matriz explícita

**P2 · oportunidade de API, não defeito de execução confirmado.** Os wrappers são majoritariamente coerentes quanto a Task/ValueTask e consumo único. Entretanto `MatchAsync` só aguarda a origem; seus callbacks são síncronos. Passar callbacks que retornam Task pode inferir `TNext = Task<R>`, produzindo `Task<Task<R>>`. Há overloads síncronos para CheckAsync e MapAsync, enquanto BindAsync e RecoverWithAsync concentram-se nos callbacks aguardáveis. EnsureAsync não recebe predicado assíncrono. As fábricas OkAsync/FailAsync retornam Task, sem fachada equivalente para ValueTask.

Fonte: [TaskExtensions.cs, linha 96](../../src/FlowOnRails/Extensions/Tasks/TaskExtensions.cs#L96) e os quatro arquivos em `Extensions/Tasks`.

Essas escolhas podem ser deliberadas. A lacuna é não oferecer uma tabela única que permita reconhecer a simetria e as exceções sem ler todos os overloads. O README já alerta sobre mistura de famílias, portanto o problema não é ausência total de orientação.

**Proposta:** publicar a matriz operação × origem × callback × retorno. Priorizar MatchAsync que aguarda a alternativa escolhida, com testes de inferência para async lambdas. Avaliar overloads síncronos de BindAsync/RecoverWithAsync por demanda. Não acrescentar todas as combinações Task/ValueTask, pois isso pode reintroduzir ambiguidades já resolvidas.

<a id="a03"></a>
## A03 Discover mantém uma superfície pública residual

**P3 · inspeção.** `TranslationBuilder.Discover` adiciona contratos com valor null no dicionário; `ProblemTranslator` ignora entradas null; o gerador atual emite `catalog.Add`, mas não `Discover`. Não há consulta pública desse catálogo descoberto. Assim, chamar Discover sozinho não disponibiliza uma tradução nem expõe informações ao consumidor.

Fontes: [TranslationBuilder.cs, linha 15](../../src/FlowOnRails.AspNetCore/Translation/Configuration/TranslationBuilder.cs#L15), [ProblemTranslator.cs, linha 33](../../src/FlowOnRails.AspNetCore/Translation/Resolution/ProblemTranslator.cs#L33) e [ProblemGenerator.cs, linha 322](../../src/FlowOnRails.AspNetCore.Generators/ProblemGenerator.cs#L322).

**Proposta:** decidir seu propósito antes de estabilizar a API: removê-lo em uma mudança compatível com a política de preview, torná-lo interno se não houver consumidor, ou implementar um catálogo consultável com finalidade concreta. Não removê-lo silenciosamente de uma versão publicada. O XML que o associa à descoberta pelo catálogo gerado deve corresponder ao gerador atual.

<a id="r01"></a>
## R01 O analisador HTTP concentra responsabilidades demais

**P2 · arquitetura por inspeção.** `EndpointMappingAnalyzer.cs` tem 1.162 linhas; `Inspection` coleta fontes, rastreia aplicações e aliases, lê DSLs, descobre controllers e Minimal APIs, consulta o motor, resolve políticas e produz diagnósticos. O problema não é o tamanho isolado: decisões de identidade, posição sintática e origem de corpos estão intercaladas, como mostram B01 e B03.

**Decomposição proposta:**

1. Um leitor semântico normaliza chamadas e argumentos em fatos imutáveis.
2. Um modelo da aplicação associa registros, grupos e endpoints e representa explicitamente o desconhecido.
3. Um resolvedor puro seleciona regras e contratos autorizados.
4. Uma camada de cobertura consulta `AnalyzeExpressions` e produz achados.
5. O adaptador Roslyn transforma achados em diagnósticos e respeita cancelamento.

Essa decomposição permite testar regras sem reconstruir aplicações inteiras. A evolução pode começar extraindo a normalização de argumentos e a fronteira de corpos externos. Não é necessário criar uma hierarquia de plugins, interfaces para cada método ou um segundo interpretador Rail.

<a id="r02"></a>
## R02 Política de visibilidade possui duas implementações

**P2 · risco de divergência.** O runtime usa `ErrorSelection`, `PolicyBuilder`, `RuleIndex` e `ErrorPolicy`. O analisador possui `Selection`, `RulesConflict`, `FindRule` e `HasAncestorMapping`. Há duplicação das regras de inclusão, precedência, exclusão e procura de ancestrais, representadas uma vez com `Type` e outra com símbolos Roslyn.

Fontes: [ErrorPolicy.cs, linha 103](../../src/FlowOnRails.AspNetCore/Visibility/Resolution/ErrorPolicy.cs#L103) e [EndpointMappingAnalyzer.cs, linha 612](../../src/FlowOnRails.AspNetCore.Generators/EndpointMappingAnalyzer.cs#L612).

A duplicação tem uma razão válida: executar o runtime durante análise não seria apropriado. O risco é mudar a política em apenas um lado. No analisador, `.OrderBy(rule => rule.Selection.Range)` torna a precedência dependente da ordem do enum; no runtime, a prioridade está explícita em `RuleIndex`.

**Proposta:** primeiro criar uma suíte diferencial usando a mesma descrição de regras e erros para comparar runtime e analisador. Depois avaliar uma pequena álgebra compartilhada ou código-fonte compartilhado, com adaptadores de relação de tipos. Preservar a independência de runtime e tooling. Compartilhar o algoritmo só se reduzir a duplicação sem tornar o modelo difícil de compreender.

**Aceite:** árvores, raízes excluídas, mesma raiz, barreiras genéricas, override por endpoint/controller e ancestrais sem mapa produzem decisões equivalentes; precedência usa uma função nomeada, não o ordinal do enum.

<a id="r03"></a>
## R03 O gerador de resumos tem invalidação ampla

**P2 · risco de desempenho ainda não medido.** `ErrorFlowGenerator` coleta todos os métodos e combina a coleção com `CompilationProvider`. A saída reconstrói um `MethodBodyResolver` e percorre todos os métodos elegíveis. O nome IIncrementalGenerator não significa que essa etapa recalcule apenas o método alterado.

Fonte: [ErrorFlowGenerator.cs, linha 26](../../src/FlowOnRails.Analyzers/ErrorFlowGenerator.cs#L26). `SummaryBuilder` pode analisar um corpo inicialmente e novamente para até 16 partições de entrada; chamadas concretas ampliam o trabalho.

Não há benchmark nesta revisão que demonstre lentidão perceptível. Também seria incorreto cachear só pelo texto do método: tipos, referências, overloads e corpos chamados podem mudar sua semântica.

**Proposta:** medir compilação fria, alteração de corpo irrelevante e alteração de callee compartilhado. Usar etapas rastreadas do gerador e contagem de análises. Só então separar extração de candidatos, dependências e emissão equatável. Preservar invalidação correta entre compilação, argumentos e efeitos.

<a id="r04"></a>
## R04 Orçamentos locais não limitam todo o custo dos analisadores

**P2 · risco de escala e responsividade.** O motor já limita blocos, profundidade e contextos, o que é positivo. Esses limites valem por sessão; o custo total cresce com a quantidade de métodos, invocações, switches e variantes. `ErrorFlowAnalyzer` analisa blocos e também consulta switches; `FlowQueries.ErrorsAt` reinterpreta o corpo por ponto. O analisador HTTP percorre árvores e listas de chamadas repetidamente e procura registros de controllers para cada conversão.

Fontes: [ErrorFlowAnalyzer.cs, linha 69](../../src/FlowOnRails.Analyzers/ErrorFlowAnalyzer.cs#L69), [FlowQueries.cs, linha 68](../../src/FlowOnRails.Analysis/Internal/FlowQueries.cs#L68) e [EndpointMappingAnalyzer.cs, linha 143](../../src/FlowOnRails.AspNetCore.Generators/EndpointMappingAnalyzer.cs#L143).

Há checagens de cancelamento em algumas fases e consultas Roslyn, mas várias varreduras e consultas semânticas não propagam o token. `RouteScopes` tem um conjunto de owners visitados para evitar repetição de escopos, mas não usa esse conjunto para encerrar o percurso de aliases; robustez contra ciclos deve ser testada, especialmente em código incompleto. Não foi reproduzido um travamento por esse caminho.

**Proposta:** agrupar consultas de pontos por corpo, indexar registrations uma vez e passar cancelamento aos acessos semânticos. Instrumentar contagens antes de criar caches de resultados. Introduzir limites compartilhados nomeados para os números hoje espalhados: 4.096 blocos, 32 de profundidade, 256 contextos, 16 iterações/variantes e 128 blocos para particionamento têm propósitos diferentes e não devem ser confundidos.

<a id="r05"></a>
## R05 O domínio abstrato e o protocolo precisam de invariantes concentradas

**P2 · documentação de arquitetura.** Há bons comentários sobre ponto fixo, aliasing, finally, callbacks e metadados. A lacuna é a especificação concentrada que permita alterar o motor ou decoder sem deduzir invariantes de vários arquivos.

Fontes: [FlowValue.cs, linha 8](../../src/FlowOnRails.Analysis/Internal/FlowValue.cs#L8), [SummaryCodec.cs, linha 12](../../src/FlowOnRails.Analysis/Internal/SummaryCodec.cs#L12) e [SummaryTypeCodec.cs, linha 81](../../src/FlowOnRails.Analysis/Internal/SummaryTypeCodec.cs#L81).

Documentar: diferença entre Bottom e desconhecido; significado de Other; combinações válidas de erro/sucesso/inválido/null; quando links de refinamento devem cair; ordem parcial e join; saídas normais versus excepcionais; particionamento completo de entradas; esquema binário de cada versão; aridades, profundidades e limites de payload; tratamento de alternativas que não casam. B02 mostra por que o tamanho de ParameterOutputs precisa fazer parte desse contrato.

**Proposta:** uma nota técnica curta do domínio e outra do protocolo, ligadas aos testes que verificam as invariantes. Acrescentar testes de propriedades de join e decodificação, corpus de payloads válidos/legados e mutações determinísticas. Não expor o estado mutável do interpretador como API pública para facilitar testes.

<a id="r06"></a>
## R06 A cobertura deve comparar representações equivalentes

**P2 · estratégia de testes.** Os 1.397 testes existentes cobrem muitos comportamentos relevantes: leis de composição, cancelamento, ValueTask de uso único, exceções, metadados, ações de editor, projeção e políticas. Os achados novos concentram-se em pares semanticamente equivalentes que atravessam representações diferentes.

Adicionar prioritariamente:

- Corpo local versus PE versus CompilationReference, incluindo handler HTTP externo.
- Chamada posicional versus nomeada versus extensão estática.
- Método versus função local versus lambda para consultas e sugestões.
- Resumo fonte versus exportado/importado, incluindo booleans e ref/out.
- Domínio runtime versus resultado abstrato em pequenos programas gerados e delimitados.
- Contrato público tipado/não tipado e Task/ValueTask, incluindo nulabilidade e resolução de overloads.

Não foi localizado um baseline declarativo da API pública no inventário. Os testes de API verificam comportamento, mas não substituem uma comparação de assinaturas e constraints. Um baseline ajuda a revisar compatibilidade antes de publicação. A CI já testa consumidores empacotados; manter essa proteção e acrescentar fronteiras, sem duplicar toda a suíte em cada configuração.

<a id="d01"></a>
## D01 Documentação mistura estado atual e histórico de preparação

**P2 · inconsistência documental confirmada.** `docs/operation-semantics.md` ainda se apresenta como contrato da linha de desenvolvimento 0.2.0. Os projetos estão em 0.4.0/0.2.0, e o changelog possui uma seção correspondente a essas versões junto de entradas em Unreleased sobre funcionalidades já presentes. O README dos analisadores termina com a afirmação de que os pacotes não foram publicados “por esta etapa de preparação”, frase que depende de um contexto de execução externo.

Fontes: [operation-semantics.md, linha 3](../../docs/operation-semantics.md#L3), [CHANGELOG.md, linha 3](../../CHANGELOG.md#L3) e [README.md, linha 341](../../src/FlowOnRails.Analyzers/README.md#L341).

A menção de que 0.3.0 introduziu tooling pode ser histórica e correta; não deve ser removida apenas por existir versão mais nova. O problema é apresentar histórico como estado atual ou exigir acesso à conversa para interpretar uma nota de publicação.

**Proposta:** identificar a versão do contrato atual, separar migrações, atribuir entradas ao pacote correto e acrescentar índice para guias de usuário, contratos, designs aceitos e planos. Marcar planos como propostas sem promovê-los a comportamento implementado. Confirmar releases reais antes de qualquer declaração sobre disponibilidade pública; esta revisão não consultou o NuGet nem o estado remoto.

<a id="d02"></a>
## D02 Contratos de borda e comentários XML precisam de precisão

**P3 · inspeção.** O XML de `RailFor<T>.Match` diz que retorna “the rail”, mas o método retorna `TNext`. Diversos wrappers descrevem operação “asynchronously” sem explicar que somente a origem é aguardada ou que o predicado é síncrono. O contrato de callbacks nulos depende do caminho executado no núcleo, enquanto builders HTTP validam argumentos de configuração imediatamente. Isso não é necessariamente um erro, mas deve ser explícito por família de API.

Fontes: [RailFor.cs, linha 132](../../src/FlowOnRails/Operations/RailFor.cs#L132), [TaskExtensions.cs, linha 86](../../src/FlowOnRails/Extensions/Tasks/TaskExtensions.cs#L86) e [ProblemBuilder.cs, linha 66](../../src/FlowOnRails.AspNetCore/Translation/Configuration/ProblemBuilder.cs#L66).

**Proposta:** corrigir tipos de retorno descritos, registrar quando callbacks são executados, exceções de rails não inicializados e a distinção entre assinatura nullable e checagem runtime. Nas factories de Instance, explicar que strings fixas são validadas e retornos de callbacks são atribuídos diretamente; decidir se essa diferença é intencional antes de mudar o comportamento.

A documentação deve explicar por que a regra existe. Não é necessário acrescentar comentários que apenas repitam cada chamada de método.

<a id="s01"></a>
## S01 Estilo e EditorConfig não refletem uniformemente as preferências atuais

**P3 · manutenção.** Há `if (...) return ...;` e `if (...) await ...;` na mesma linha em wrappers, summaries XML com indentação extra e estilos diferentes para usings/namespace. O EditorConfig prefere explicitamente tipos em vez de var e chaves, enquanto as preferências fornecidas favorecem var quando legível e permitem omitir chaves em instruções simples.

Fontes: [TaskOfTExtensions.cs, linha 58](../../src/FlowOnRails/Extensions/Tasks/TaskOfTExtensions.cs#L58) e [.editorconfig, linha 83](../../.editorconfig#L83).

**Proposta:** alinhar configuração e convenções confirmadas; corrigir apenas arquivos já tocados pelas tarefas. Manter corpo de if na linha seguinte, separar validação, operação e retorno quando isso explicar a sequência. Evitar uma reformatação global que obscureça correções funcionais. Tratar comprimento de expressão como critério de leitura, não como métrica de qualidade isolada.

<a id="s02"></a>
## S02 Leitura descartada de IsSuccess realiza validação implícita

**P3 · clareza de intenção.** Bind e RecoverWith executam `_ = next.IsSuccess` para rejeitar rails não inicializados retornados por callbacks. A regra está documentada, mas a instrução local parece uma leitura descartável, podendo ser removida por um mantenedor que não conheça seu efeito.

Fontes: [Rail.cs, linha 88](../../src/FlowOnRails/Operations/Rail.cs#L88) e [RailFor.cs, linha 122](../../src/FlowOnRails/Operations/RailFor.cs#L122).

**Proposta:** introduzir um pequeno método interno com nome que expresse validação, ou um comentário curto junto ao padrão se a extração não compensar. Não adicionar um framework de validação. Preservar testes que demonstram exceção para default e ausência de execução em falha anterior.

Os quatro arquivos async totalizam 997 linhas. Parte da repetição é o custo de oferecer famílias e formas distintas; ela não justifica uma abstração genérica difícil de ler. Uma matriz de contrato e helpers mínimos são preferíveis a gerar toda a biblioteca apenas para eliminar linhas semelhantes.

<a id="p01"></a>
## P01 A DLL de análise compartilhada exige política de versões

**P2 · risco de distribuição, não conflito reproduzido.** Base, API e satélite transportam FlowOnRails.Analysis. O verificador exige que os três pacotes da mesma execução contenham bytes iguais, proteção útil. Releases independentes e atualizações de apenas um pacote podem criar combinações não cobertas pela verificação de um conjunto recém-empacotado.

Fontes: [verify-packages.py, linha 66](../../scripts/verify-packages.py#L66) e [cd.yml, linha 71](../../.github/workflows/cd.yml#L71).

**Proposta:** documentar compatibilidade suportada entre versões e testar combinações antiga/nova relevantes, tanto no compilador quanto em um host de editor representativo. O teste com base publicada no workflow do satélite já é uma proteção real; não o substituir por uma afirmação genérica de isolamento. Não concluir que há conflito de carregamento sem reproduzi-lo.

## DRY OCP KISS e limites de abstração

**DRY:** a duplicação de política merece testes diferenciais; a repetição Task/ValueTask precisa de matriz de contrato; reconhecimento de corpos e argumentos deve ser centralizado. A igualdade textual de dois trechos não é razão suficiente para extrair uma dependência compartilhada.

**OCP:** os dispatches por tipo de operação e nome de método no interpretador são pontos fechados que exigem alteração ao adicionar semântica. Isso é aceitável em um interpretador de um vocabulário conhecido. O objetivo deve ser localizar a mudança e exigir um teste de contrato, não permitir handlers arbitrários de terceiros alterarem as garantias do motor. Um catálogo interno de operadores reconhecidos pode facilitar a auditoria sem criar extensibilidade pública prematura.

**KISS e responsabilidade única:** separar o analisador HTTP em fases puras oferece ganho concreto. Espalhar `MethodFlowAnalysis` em arquivos partial já organiza o texto, mas não separa o estado compartilhado de sessão; futuras mudanças devem preservar invariantes de alcance, exceções e efeitos. Não reescrever o motor inteiro para seguir uma sigla.

**Arquitetura a preservar:** satélite usa API estruturada; runtime não depende de Roslyn; política não lê propriedades para decidir exposição; gerador projeta apenas contratos mapeados; snapshots evitam mutação de configuração durante requisições; contratos abertos permanecem abertos; ausência de diagnóstico não é prova de exaustividade.

## Funcionalidades e projetos candidatos

Estas são propostas de evolução, não funcionalidades faltantes em um contrato já prometido. Esforço é relativo e não representa estimativa em dias.

| ID | Ideia | Benefício e limite | Esforço | Condição de aceite |
|---|---|---|---|---|
| <a id="f01"></a>F01 | MatchAsync com callbacks aguardáveis | Evita await duplo e harmoniza terminação de pipelines; preservar inferência | Médio | Uma alternativa executada, aguardo completo, falhas/cancelamento propagados, Task e ValueTask |
| <a id="f02"></a>F02 | Diagnósticos de uso perigoso de async | Avisar quando Map carrega awaitable ou Action descarta tarefa onde isso é provavelmente acidental | Médio | Sem warning para intenção explícita; exemplos de inferência e async void; severidade configurável |
| <a id="f03"></a>F03 | Traverse e sequência assíncrona | Processar elementos com parada no primeiro erro sem materializar todos os trabalhos | Médio | Ordem, descarte do enumerador, cancelamento e consumo único definidos; paralelismo separado |
| <a id="f04"></a>F04 | Validação acumulativa separada | Reunir múltiplos erros independentes de formulário ou importação | Médio | Não mudar Bind fail-fast; coleção de erros tipada e política de ordem documentadas |
| <a id="f05"></a>F05 | Explicação de origem de erros | Navegar de um erro retornado até chamada, ramo ou metadata que o introduziu | Alto | Grafo limitado e opcional, posições válidas, não confundir explicação com prova |
| <a id="f06"></a>F06 | Catálogo HTTP e integração OpenAPI | Documentar status e contratos declarados sem executar callbacks de configuração | Alto | Modelo explícito para status; respostas genéricas e condicionais identificadas; sem expor dados ocultos |
| <a id="f07"></a>F07 | Laboratório de robustez dos analisadores | Projeto de corpus, fuzzing determinístico e comparação fonte/PE/CompilationReference | Médio | Reproduções mínimas, seeds estáveis, AD0001 proibido, limites de tempo e memória |
| <a id="f08"></a>F08 | Benchmarks do motor e do runtime | Separar alocação e tempo de pipeline do custo de compilação/análise | Médio | Cenários frios/incrementais, muitos switches, chamadas compartilhadas, loops e variantes |
| <a id="f09"></a>F09 | Catálogo de exemplos por domínio | Pequenos projetos de validação, persistência, Minimal API e MVC | Baixo | Exemplos compiláveis, erro original preservado, recuperação e fallback demonstrados |
| <a id="f10"></a>F10 | Extensões de observabilidade opcionais | Integrar Activity/Metrics ou logging com Tap/TapError sem adicionar dependências ao núcleo | Médio | Opt-in, sem dados sensíveis por padrão, sem transformar exceções em erros de domínio |

**Ordem sugerida:** F07 junto às correções, F01 e F02 para uma atualização de experiência de desenvolvimento, F03/F04 se houver demanda concreta, F05/F06 depois de consolidar o modelo dos analisadores. F08 deve anteceder qualquer reestruturação motivada por desempenho. Um projeto separado de exemplos e benchmarks pode evoluir sem ampliar o contrato do núcleo.

Não priorizar agora: um interpretador completo de C#, supressão de warnings de exaustividade, tradução automática de toda exceção em Error, autoexposição de propriedades de erros, plugins públicos para semântica arbitrária ou uma hierarquia de sucesso substituindo valores de domínio. Essas expansões alterariam garantias importantes e ampliariam muito o escopo.

## Sequência de implementação sugerida

1. **Estabilidade:** corrigir B01 e B02 com reproduções convertidas em testes de regressão. Manter a análise dos endpoints independentes após contexto indisponível.
2. **Consistência:** corrigir B03/B04 e decidir A01. Produzir a matriz A02 e baseline de API antes de novos overloads.
3. **Manutenção orientada pelos achados:** extrair normalização e resolução de corpos do analisador HTTP; adicionar equivalência de políticas e protocolo documentado. Evitar refatoração abrangente sem critérios de aceite.
4. **Experiência de uso:** implementar uma pequena seleção de F01/F02/F09; revisar documentação e changelog para o conjunto final.
5. **Preparação de release:** executar validação Release completa, .NET 10/11, consumidores empacotados e combinações de dependências suportadas; revisão e publicação continuam sendo decisões separadas.

## Validação executada

| Verificação | Resultado |
|---|---|
| SDK local | 10.0.115, runtime .NET 10.0.15 |
| `dotnet test FlowOnRails.slnx --no-restore --verbosity minimal` | 1.397 aprovados, zero falhas, zero ignorados |
| FlowOnRails.Tests | 92 aprovados |
| FlowOnRails.PublicApi.Tests | 705 aprovados |
| FlowOnRails.Analyzers.Tests | 377 aprovados |
| FlowOnRails.AspNetCore.Tests | 110 aprovados |
| FlowOnRails.AspNetCore.Generators.Tests | 113 aprovados |
| Testes Python de seleção de release | 6 aprovados |
| Build dos exemplos ASP.NET e Analysis | Ambos compilaram, sem warnings nem erros |
| Build do projeto de reproduções | Compilou sem warnings nem erros |
| Empacotamento Debug dos três projetos | Pacotes criados; estrutura e identidade da DLL Analysis aprovadas pelo verificador |
| Reproduções adicionais | B01, B02, B03, B04 e A01 confirmados |
| Consumidores isolados .NET 10 | Núcleo compilou e executou; ASP.NET compilou, mas Kestrel não pôde abrir socket (SocketException 13, Permission denied); etapas seguintes não concluídas |

As reproduções estão fora da solução para não alterar a suíte oficial durante a análise. Executar a partir da raiz:

```sh
dotnet build docs/reviews/2026-11-30-evidencias/Reproducoes.csproj --disable-build-servers -m:1
dotnet docs/reviews/2026-11-30-evidencias/bin/Debug/net10.0/Reproducoes.dll
```

O programa imprime resultados observados e captura a exceção de B02 para continuar os demais casos. Código de saída zero desse programa não significa ausência de bugs. B04 usa reflexão apenas para observar a consulta interna; não recomenda essa dependência para consumidores da API.

**Limites:** .NET 11 não está instalado neste ambiente; seus testes, C# 15 e runtime async não foram executados nesta revisão. Não houve benchmark, medição de cobertura, teste visual de ações de IDE, consulta ao estado de publicação remoto ou auditoria de dependências externas. A validação executada foi Debug/.NET 10 e não substitui o pipeline Release de preparação de versão. O cenário de membro privado ocultando propriedade de base foi sondado e compilou sem erro; não foi registrado como bug.
