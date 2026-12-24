# Proposta de implementação: análise de fluxo de erros

Data: 2026-11-09. Documento local de discussão; permanecer fora dos commits.

Esta proposta não implementa o analisador nem fixa uma nova API pública. Os nomes internos e o formato de metadados abaixo são sugestões de implementação. Não há solicitação de publicação.

## Comportamento já definido na conversa

- Analisar os tipos de `FlowOnRails.Error` que podem sair de uma operação.
- Oferecer a informação por `DiagnosticSeverity.Info`.
- Pertencer ao pacote base; ativação explícita e desativado inicialmente.
- Inferir métodos concretos e preservar a informação entre assemblies.
- `FailsWith<TError>` é o nome preferido para anotações de contratos.
- Chamadas por interface continuam com conjunto aberto, mesmo anotadas ou com implementações conhecidas. As anotações não autorizam exaustividade.
- Exceções e cancelamento não viram erros do domínio automaticamente.
- Supressão de avisos de switch e consumidores ASP.NET Core/localização são aplicações posteriores do mesmo motor.

## Resultado da análise

A análise calcula uma aproximação conservadora dos resultados que podem chegar ao retorno normal. Não promete provar a viabilidade de todos os caminhos do programa.

Um resultado fechado contém um limite superior completo dos tipos possíveis dentro do modelo suportado. Ele pode conter tipos adicionais decorrentes de condições que a análise não conseguiu resolver. Fechado não significa que cada tipo listado necessariamente ocorrerá.

Um resultado aberto conserva os tipos identificados ou declarados e as razões pelas quais outras falhas podem existir. Ausência de metadados, operação não suportada, despacho aberto e orçamento excedido não equivalem a conjunto vazio.

Não precisamos classificar tipos como domínio ou infraestrutura pelo namespace ou assembly. Essa classificação não é confiável e não determina a semântica dos contratos.

### Valores abstratos

O motor precisa acompanhar mais do que trilhos:

| Valor | Informação acompanhada |
|---|---|
| Erro | Tipos exatos, famílias de subtipos, dependências de parâmetros e origens desconhecidas |
| Trilho | Possibilidade de sucesso e seu valor abstrato; possibilidade de falha e seu erro abstrato; possibilidade de estado inválido |
| Awaitable | Descrição do valor obtido quando a espera termina normalmente |
| Booleano | Constante ou condição reconhecida sobre outro valor, como o resultado de `TryUnwrap` |
| Callback | Lambda/função local/grupo de métodos conhecido, parâmetro simbólico ou alvo desconhecido |
| Outros valores | Desconhecido do tipo estático, com informação adicional somente onde útil |

`Bottom` representa ausência de execução/retorno normal e é diferente de sucesso sem falhas e de informação desconhecida. `default(Rail)` é inválido; não pode ser interpretado como sucesso ou como falha sem tipo.

Exemplos de descrição de erros:

```text
Exact(InvalidCpf)
SubtypesOf(ValidationError)
ErrorFromParameter(0)
Unknown(InterfaceDispatch, IUserRepository.FindByCpf)
```

`new ValidationError(...)` identifica o tipo criado mesmo se o record não for sealed. Um parâmetro declarado `ValidationError` admite subclasses; não deve ser convertido em tipo exato. Um parâmetro de tipo `TError` conserva sua identidade simbólica até a substituição no ponto de chamada.

Separar a informação usada para garantia de cobertura da informação de apresentação. Quando existe uma origem totalmente desconhecida, os tipos conhecidos continuam úteis para a mensagem, mesmo que o limite superior geral já seja `Error`.

### Estado de um ponto do programa

Um ambiente associa valores abstratos a locais, parâmetros e capturas temporárias do CFG (`CaptureId`). Atribuições fortes a locais substituem seu estado. Encontros de caminhos calculam a união conservadora dos estados possíveis.

Condições reconhecidas refinam os caminhos. Exemplo: `IsFailure` exclui sucesso no ramo verdadeiro; `TryUnwrap` relaciona o booleano retornado, os parâmetros out e o trilho de origem. A relação só permanece enquanto os valores envolvidos não forem sobrescritos.

`TryUnwrap` e `Match` precisam preservar os tipos de erro para o consumidor, mesmo quando o método consumidor retorna `string` ou outro valor comum. Portanto, não podemos analisar somente corpos cujo próprio retorno é Rail.

Valores Rail são structs; copiar um local não cria automaticamente um alias mutável do struct. Capturas por callbacks, ref/out, campos, propriedades e coleções exigem regras próprias. Se uma chamada desconhecida puder alterar um valor acompanhado, invalidar a informação afetada. Não assumir que toda chamada que retorna void é pura.

## Organização sugerida

```text
src/FlowOnRails/
    Analysis/FailsWithAttribute.cs
    Analysis/FlowAnalysisMetadataAttribute.cs

src/FlowOnRails.Analyzers/
    Symbols/                 reconhecimento da API e normalização de chamadas
    Analysis/                valores, estados e interpretação do CFG
    Summaries/               dependências, resumos e resolução de ciclos
    Metadata/                leitura e escrita do formato versionado
    ErrorFlowAnalyzer.cs     apresentação Info
    ErrorFlowGenerator.cs    exportação dos resumos

tests/FlowOnRails.Analyzers.Tests/
```

Começar com uma única DLL de tooling `netstandard2.0` contendo motor, analyzer e generator, alinhada ao padrão do gerador existente. Manter os componentes internos separados, sem criar de início um framework público de análise. O pacote base distribui a DLL como analyzer; não ganha uma dependência de execução em Roslyn.

`FailsWith<TError>` e o atributo de metadados ficam no assembly base para identidade estável. Namespace e forma final da API ainda precisam ser decididos. Uma primeira forma repetível de aridade um basta para representar vários erros; outras aridades são conveniência de API.

O motor é compartilhado como código, não como instância mutável entre generator, analyzer e outros pacotes. Cada execução trabalha com a compilação que recebeu. Um analisador de satélite pode futuramente usar o mesmo leitor/motor; não depender de localizar outro analisador na memória.

O analyzer precisa poder consultar corpos gerados presentes na compilação final quando uma chamada do usuário depender deles. A política de código gerado deve separar analisar uma dependência de emitir Infos dentro dos arquivos gerados: consultar seus corpos não exige apresentar diagnósticos nesses arquivos.

## Reconhecimento da biblioteca

Resolver `FlowOnRails.Error`, `Rail`, `RailFor<T>`, Task/ValueTask e os contêineres de extensão pelos símbolos da compilação. Comparar símbolos com `SymbolEqualityComparer.Default`; para overloads, conferir assinatura, aridade e tipos de parâmetros/retorno. Não reconhecer um método apenas pelo nome `Bind` ou `Fail`.

Normalizar uma chamada para uma descrição com receptor, argumentos por parâmetro, substituições genéricas e operação conhecida. Preservar as substituições ao usar `OriginalDefinition` como chave. Distinguir chamada de instância, extensão clássica reduzida, extensão chamada estaticamente e membros de blocos `extension(...)` do C# 14.

Constatação prática com Roslyn 5.0.0 e o assembly real compilado em memória: `TaskOfTExtensions.extension<T>(...).BindAsync<U>(...)` é apresentado como `IsExtensionMethod == false`; o contêiner tem `IsExtension == true`; o receptor está em `IInvocationOperation.Instance`. `AssociatedExtensionImplementation` veio nulo para esse símbolo importado de metadados. Não basear a normalização apenas em `ReducedFrom` ou nessa associação opcional.

Chamadas dos operadores da biblioteca usam modelos semânticos explícitos. Não reanalisar os corpos de todos os operadores a cada chamada. Confrontar os modelos com os testes e o contrato da versão da biblioteca; uma assinatura não reconhecida vira desconhecida, em vez de ser presumida equivalente.

## Algoritmo dentro de um método

1. Obter o corpo semântico e seu CFG. No analyzer, usar ações de bloco/operação e `GetControlFlowGraph`; para um método chamado, obter corpo e CFG sob demanda pelos símbolos/modelo semântico. No generator, partir das declarações e obter as operações com a compilação disponível.
2. Inicializar a entrada com valores simbólicos dos parâmetros e receptor.
3. Propagar estados por uma fila de blocos. Avaliar as operações na ordem; avaliar `BranchValue`; refinar e combinar estados nas saídas.
4. Reagendar um sucessor somente se seu estado de entrada mudar. Repetir até estabilizar ou atingir um limite de trabalho.
5. Acumular somente valores nas saídas normais de retorno, respeitando regiões de tratamento de exceções.
6. Conservar resultados nos pontos relevantes para os diagnósticos e produzir o resumo do método.

No CFG, não procurar somente `IReturnOperation`: no experimento, o valor retornado estava em `BasicBlock.BranchValue` com ramo de semântica `Return`. Expressões condicionais e switch também usam capturas temporárias.

Interpretar no primeiro recorte: declarações e atribuições locais, referências a parâmetros, criação de erros, conversões, chamadas, condicionais, retornos e capturas. Acrescentar refinamentos de tipos e booleans de forma explícita. Em um `is InvalidCpf`, o ramo verdadeiro restringe os tipos; no falso, remover somente o que foi de fato excluído pelo teste. Condições arbitrárias não recebem provas inventadas.

Loops usam ponto fixo local. Limites de tamanho de tipos/expressões exigem alargamento para desconhecido ou família mais ampla; nunca truncar uma lista e continuar chamando-a completa.

`try`, `catch`, filtros e `finally` não podem ser tratados como meros sucessores normais. O CFG usa regiões e semânticas específicas. Até suportar corretamente uma construção que afeta o resultado, conservar informação parcial e marcar o resumo aberto. Um catch que retorna `Rail.Fail(...)` introduz uma falha explícita; uma exception não capturada não é um `Error`. A ordem de avaliação do retorno em relação ao finally também precisa de testes.

## Modelos dos operadores

| Operação | Regra proposta |
|---|---|
| `Rail.Ok` | Sucesso, sem falha externa |
| `Rail.Fail` | Falha com a descrição abstrata do argumento de erro |
| Conversão de Error para Rail | A mesma construção de falha |
| Conversão de TValue para RailFor | Construção de sucesso; distinguir da conversão de Error |
| Conversão RailFor para Rail | Preservar estado/erro, descartar valor |
| `Map` | Preservar falhas de entrada; avaliar callback somente no sucesso e encapsular seu retorno como valor |
| `Bind` | Preservar falhas de entrada; unir o resultado do callback somente quando sucesso de entrada for possível |
| `Check` | Como Bind para falhas, preservando o valor original quando o callback tiver sucesso |
| `Ensure` | Preservar falhas; no sucesso, considerar o erro fornecido/criado se o predicado puder ser falso |
| `MapError` | Aplicar o callback somente ao erro; substituir pelo erro retornado, respeitando suas condições |
| `Recover` | Converter os caminhos de falha em sucesso se o callback retornar normalmente |
| `RecoverWith` | Substituir caminhos de falha pelos trilhos do fallback; pode repropagar o erro recebido |
| `Tap`, `TapIf`, `TapError` | Preservar resultado; resultados Rail descartados pelo callback não viram falha externa |
| `Match` | Interpretar os retornos dos callbacks aplicáveis; se o retorno for Rail, acompanhar esse resultado |
| `TryUnwrap` | Relacionar sucesso/falha, valor extraído e erro extraído aos ramos do consumidor |
| `Select` / `SelectMany` | Usar a semântica de Map/Bind conforme o símbolo resolvido |

Os modelos precisam considerar efeitos de callbacks sobre capturas quando relevantes. Desconhecer os efeitos não autoriza assumir imutabilidade de locais capturados.

Importante: `Map(_ => new E())` normalmente retorna sucesso contendo E. Não introduz uma falha externa por aparecer um Error dentro do callback. O mesmo cuidado vale para `Rail.Ok<Error>(...)` e para Rail aninhado como valor de sucesso.

Um `MapError(_ => new PublicError())` pode fechar a saída mesmo recebendo um conjunto aberto. Um `MapError(error => error)` preserva a abertura. A incerteza acompanha o valor que sai da transformação, não marca o método inteiro irreversivelmente.

## Resumos entre métodos

Usar resumos relacionais: descrevem o resultado em função dos parâmetros/receptor/callbacks, em vez de armazenar só uma lista plana.

```csharp
Rail Forward(Rail input) => input;
Error Keep(Error error) => error;
Rail Run(Func<Rail> callback) => callback();
```

Os resumos são, respectivamente: devolver o trilho do parâmetro; devolver o erro do parâmetro; devolver o resultado da invocação do callback. No ponto de chamada, substituir os argumentos reais por suas descrições abstratas.

Representar somente dependências suportadas. Se um wrapper tem uma transformação que não conseguimos representar, exportar um resumo mais amplo e aberto. Não exportar o corpo C# inteiro nem prometer um interpretador completo entre assemblies.

Métodos auxiliares retornando Error ou Task/ValueTask de Error também podem precisar de resumo, mesmo sem retornar Rail. Não somar indiscriminadamente erros de todos os métodos chamados: só entram os valores que alcançam o resultado após as operações e os desvios.

Criar grafo de dependências e resolver componentes fortemente conectados para recursão. Não usar recursão ingênua de `Lazy<Summary>`, que pode reentrar ou travar. A aproximação inicial provisória pode ser bottom durante o cálculo; nenhum resultado provisório pode ser publicado como completo. Se o componente não estabilizar dentro do orçamento, ampliar os resultados afetados para desconhecido e propagar a mudança aos dependentes.

Substituições genéricas recursivas podem produzir infinitos tipos como `E<T>`, `E<List<T>>`, etc. Exigem limite estrutural/alargamento, não apenas detectar se o mesmo nome de método já foi visitado.

## Interfaces, virtuais e delegates

- Chamada por interface: tipos previstos pelo contrato + origem aberta. Não fechar por contagem de implementações conhecidas ou configuração aparente de DI.
- Chamada virtual com alvo não determinado: mesma política de abertura. Uma chamada não virtual, `base` ou um alvo concreto comprovado pode usar o corpo correspondente, conforme o caso suportado.
- Lambda, função local e grupo de métodos conhecidos: analisar corpo/resumo no contexto dos argumentos e capturas.
- Delegate arbitrário: efeito simbólico se for parâmetro de resumo; desconhecido quando não houver informação suficiente no ponto de consumo.
- Dynamic/reflection/proxies de runtime: sem inferência de implementação; preservar desconhecido na dependência afetada.

Não diagnosticar a presença de um erro extra como violação de um contrato fechado da interface. FailsWith descreve possibilidades documentadas; sua ausência não proíbe outros erros. Eventual sugestão para atualizar o contrato é um recurso separado e não pode deduzir domínio/infraestrutura pelo assembly.

## Task, ValueTask e sequências

Começar com await, fábricas da biblioteca, Task.FromResult, ValueTask.FromResult/construtor suportado e ConfigureAwait. A espera extrai a descrição do resultado normal; não converte exceptions/cancelamento em falhas do domínio. As famílias e a ponte BindValueTaskAsync usam os mesmos modelos de erro, respeitando as assinaturas reais.

Corpos async são analisados antes do lowering para state machines. Não inspecionar MoveNext ou IL. Não transformar o ato de criar um awaitable em retorno imediato de seu Rail interno para os pontos de apresentação.

Uma coleção de Rails é outro domínio de dados. O primeiro recorte pode deixá-la desconhecida; uma extensão futura acompanha tipos dos elementos, enumeração e efeito de Combine/SelectErrors/Partition. Combine não agrega erros: propaga a primeira falha encontrada. Não aplicar a semântica de Bind do Rail indiscriminadamente ao Bind de IEnumerable.

## Metadados entre assemblies

O generator emite atributos no nível do assembly, sem exigir partial em métodos/classes nem alterar assinaturas existentes. Atributos de contrato ficam escritos pelo consumidor na interface; atributos de resumo são gerados.

Modelo conceitual, sem fixar sintaxe pública:

```text
FlowAnalysisMetadata(
    schemaVersion,
    methodKey,
    serializedSummary)
```

O resumo transporta estado de sucesso/falha, tipos/famílias, dependências representáveis de parâmetros/callbacks e abertura. Deve conservar a ordem das transformações quando preserva uma dependência ainda aberta. Uma simples lista de "chamadas abertas" unida posteriormente aos erros de implementações é incorreta depois de MapError/Recover.

Usar identificadores estruturados de método/tipo, qualificados pelo assembly e com parâmetros genéricos por posição. DocumentationCommentId é candidato para declarações comuns, acompanhado da identidade do assembly. Não usar ToDisplayString como identidade. Resolver overloads, tipos aninhados e substituições explicitamente.

Para métodos em blocos extension do C# 14, o experimento mostrou IDs contendo nomes sintetizados de agrupamento. Precisamos de identidade canônica baseada no contêiner estático, receptor e assinatura, validada entre fonte e metadados. Não congelar hashes sintetizados como protocolo público.

Erros privados/file-local não podem ser referenciados cegamente por typeof em um atributo no nível do assembly. O formato precisa aceitar identidade textual e limite superior resolvível. Se o tipo exato não puder ser resolvido pelo consumidor, manter a lacuna e a indicação de erro inacessível; não apagá-lo da lista e declarar cobertura completa. Tipos genéricos abertos exigem codificação estrutural, pois typeof não representa qualquer substituição de parâmetro de método nesse local.

O leitor rejeita versões desconhecidas e payloads inválidos de modo conservador, sem falhar o build do consumidor. Ausência de entrada para um método não significa ausência de erros. Validar os resumos contra a assinatura do método e os tipos resolvidos.

Exportar métodos consumíveis e os resumos internos necessários para compô-los. Evitar obrigar o consumidor a enxergar métodos privados ausentes no reference assembly; suas contribuições podem ser incorporadas ao resumo exportado. Não distribuir um call graph bruto de todo o programa sem necessidade.

O experimento confirmou que um atributo de manifesto no nível do assembly foi preservado em emissão metadataOnly/includePrivateMembers=false e pôde ser lido por um consumidor. Isso ainda precisa de testes de empacotamento com reference assemblies reais do MSBuild.

### Código de outros generators

Um generator não pode depender da saída normal de outro generator da mesma rodada. Confirmado no driver do Roslyn: o observador não viu o tipo produzido, enquanto a compilação final o viu.

Consequência: o analyzer pode analisar a compilação final e descobrir mais sobre código gerado. O exportador anterior não pode alegar conhecer esse corpo; precisa exportar a dependência afetada como aberta. Não usar o próprio manifesto local como substituto obrigatório da análise do código disponível ao analyzer.

Um generator futuro do ASP.NET também não deve depender de ler o manifesto recém-gerado pelo generator base na mesma rodada. Ele precisará do motor compartilhado para a fonte atual e do leitor de metadados das referências, ou de outro contrato de integração. Isso não impede um analyzer de consumir os atributos presentes na compilação final.

## Apresentação Info e ativação

Proposta de regra inicial: apresentar o resumo no ponto de chamada/pipeline que retorna Rail, Task<Rail> ou ValueTask<Rail>, incluindo formas tipadas. Mensagens de exemplo:

```text
Erros possíveis: InvalidCpf, UserNotFound. Outros erros podem ocorrer
por meio de IUserRepository.FindByCpf.
```

```text
Erros possíveis: PublicError. Nenhum outro tipo de erro foi identificado
como possível dentro do escopo suportado pela análise.
```

A segunda mensagem deve ser revisada para comunicar completude sem prometer precisão exata. Uma forma mais curta seria "Erros possíveis: PublicError. Conjunto fechado pela análise."

Evitar um Info em cada fábrica/operador de uma mesma cadeia. Selecionar o ponto externo relevante e preservar detalhes/origens nas propriedades do diagnóstico. A política exata de local de apresentação ainda é ajustável; a severidade Info está definida.

Uma opção MSBuild como FlowOnRailsEnableFlowAnalysis controla tanto analyzer quanto exportador, com valor inicial false, exposta via CompilerVisibleProperty. Checar a opção antes de construir CFGs ou resolver o grafo. O custo de carregar o componente existe mesmo desativado; não prometer custo literalmente zero.

Para não exigir duas ativações, a regra Info pode ser enabled-by-default internamente, mas só é registrada/executada quando a flag estiver ligada. A severidade continua configurável pelo editorconfig. Desligar apenas a apresentação não precisa impedir a exportação quando a análise tiver sido explicitamente ativada.

## Desempenho e isolamento

- Analisar métodos sob demanda e armazenar resumos por compilação; o exportador visita os necessários para as entradas publicadas.
- Não depender da ordem dos callbacks do analyzer, nem de uma varredura global ao final para todos os Infos da IDE.
- Não usar cache estático de ISymbol/Compilation que retenha projetos antigos ou misture versões.
- Respeitar CancellationToken; não publicar um resumo parcial cancelado como completo.
- Usar estruturas imutáveis/equivalentes por valor no pipeline incremental e strings/IDs nos resultados serializáveis.
- A semântica pode mudar com alterações em outros arquivos/referências. Não invalidar somente por hash do corpo textual.
- Não presumir que IIncrementalGenerator faz uma análise global ficar barata automaticamente. Medir quantos métodos são reanalisados por alteração e o custo de edição/build.
- Não criar cache compartilhado em disco entre projetos nem subir a análise para uma solução invisível à Compilation.

## Sequência de implementação

1. Motor intramétodo e Info: fábricas, conversões, locais, retornos, ramos, parâmetros Error/Rail e desconhecido explícito. Critério: não incluir erro criado e descartado; não perder erro após atribuições/joins; emissão somente com opt-in.
2. Modelos dos operadores síncronos, callbacks, funções locais e extração por Match/TryUnwrap. Critério: distinguir adição, transformação, recuperação e simples observação.
3. Resumos relacionais e chamadas entre métodos, contratos de interface abertos, genéricos e recursão com orçamento. Critério: Forward/Keep/Run e ciclos não perdem erros nem inventam fechamento.
4. Async e LINQ query: Task/ValueTask/ConfigureAwait, extensões C# 14 e conversões entre shapes. Critério: paridade dos conjuntos com os caminhos síncronos equivalentes.
5. Generator, formato versionado e testes entre compilações/pacotes. Critério: preservar relações, abertura e substituições em consumidores reais, inclusive reference assemblies e métodos vindos de outros generators.
6. Cobertura de switch e supressor em incremento separado. Critério: só suprimir quando o limite superior inteiro é coberto, incluindo null quando aplicável, herança, guards e padrões condicionais.

São incrementos de construção do recurso completo, não uma proposta de publicar versões incompletas. Manter commits pequenos quando a implementação for solicitada; não incluir esta nota local nos commits.

## Casos de validação indispensáveis

- Erros por retorno implícito e Rail.Fail; erros construídos mas descartados.
- Locais sobrescritos, ramos, loops, retornos antecipados e capturas do CFG.
- Rail.Fail<T>(new E()).Bind(callback) não executa callback; callbacks descartados em Tap não propagam o Rail retornado.
- Map que produz Error como valor, Ok<Error>, Recover cujo TValue é Error e Rail aninhado.
- MapError que troca todos os erros, troca alguns e preserva os demais; entrada aberta fechada por encapsulamento total.
- Recover remove falhas; RecoverWith introduz falhas ou repropaga as originais.
- TryUnwrap direto e com bool intermediário, erro sobrescrito depois, Match em consumidores sem retorno Rail.
- Tipos exatos não sealed, famílias, herança, parâmetros de tipo, métodos e tipos genéricos construídos.
- Interface anotada/não anotada continua aberta; a existência de uma implementação visível não muda a regra.
- Delegate desconhecido, captura mutada e chamadas ref/out invalidam o que precisa ser invalidado.
- Async lambda, grupo de método, função local e extensões C# 14 em fonte e referência compilada.
- Recursão direta/mútua, explosão de genéricos e orçamento excedido não produzem certificado de completude falso.
- Default inválido, throw/cancelamento, catch com Rail.Fail e regiões finally.
- Metadados ausentes, inválidos, de versão futura, tipos privados/file-local e overloads homônimos de assemblies diferentes.
- Mesmo resultado relevante ao usar a biblioteca como ProjectReference e como NuGet/reference assembly.
- Generator observador não fecha chamadas cujo corpo foi emitido por outro generator depois de sua entrada.
- Flag desligada não constrói CFGs; editorconfig consegue silenciar o Info sem afetar a política definida para exportação.

## Verificação técnica já realizada para esta proposta

Experimento descartável fora do repositório, em /tmp, executado com .NET SDK 10.0.100 e Microsoft.CodeAnalysis.CSharp 5.0.0 já disponível localmente:

- Compilou o código real de src/FlowOnRails em memória.
- Compilou consumidor contra MetadataReference desse assembly.
- Inspecionou CFGs de retorno implícito, atribuições condicionais, async/BindAsync/lambda e TryUnwrap/switch.
- Confirmou BranchValue/Return, capturas de fluxo, forma dos símbolos de extension blocks e CFG próprio da lambda.
- Executou dois generators e distinguiu a entrada do segundo da compilação final.
- Emitiu e leu um manifesto assembly-level através de uma referência metadata-only.

Esses testes validam os pontos de API listados; não validam um analisador já implementado nem garantem o desempenho do algoritmo proposto.

## Fontes primárias consultadas

- [ControlFlowGraph](https://learn.microsoft.com/en-us/dotnet/api/microsoft.codeanalysis.flowanalysis.controlflowgraph?view=roslyn-dotnet-5.0.0)
- [OperationBlockAnalysisContext](https://learn.microsoft.com/en-us/dotnet/api/microsoft.codeanalysis.diagnostics.operationblockanalysiscontext?view=roslyn-dotnet-5.0.0)
- [IMethodSymbol e extensões clássicas/C# 14](https://github.com/dotnet/roslyn/blob/main/src/Compilers/Core/Portable/Symbols/IMethodSymbol.cs)
- [Incremental Generators Cookbook: isolamento, cache e opções](https://github.com/dotnet/roslyn/blob/main/docs/features/incremental-generators.cookbook.md)
- [Configuração de análise interprocedural dos analisadores Microsoft](https://github.com/dotnet/sdk/blob/main/src/Microsoft.CodeAnalysis.NetAnalyzers/docs/analyzer-configuration.md)
- [Severidades de diagnósticos](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/configuration-options)
