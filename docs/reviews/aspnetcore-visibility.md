# Revisão do núcleo de visibilidade ASP.NET Core

Iniciada em 2026-11-04. Revisão em andamento pelo autor.

Este documento registra pontos para revisão posterior. Não aplicar alterações na
implementação enquanto os pontos estiverem sendo levantados, salvo solicitação
explícita. Nomes propostos abaixo ainda não foram aprovados.

## Pontos registrados

- [x] **Remover condição redundante em `ErrorSelection.Contains`.** Depois do
  tratamento de raízes iguais, `Matches(other.Root)` já retorna `false` quando
  o alcance é `Exact`. Portanto, `Range != ErrorRange.Exact` repete uma garantia
  já estabelecida pelo fluxo. A simplificação proposta é retornar apenas
  `Matches(other.Root)` nesse trecho.
- [x] **Revisar os nomes `Matches` e `Contains`.** Os métodos têm responsabilidades
  distintas: verificar um tipo dentro da seleção e verificar se uma seleção
  inteira cabe em outra. Avaliar nomes que expressem essa diferença. Sugestões
  discutidas: `IncludesType` e `ContainsSelection`; escolha ainda pendente.
- [x] **Explicitar `ErrorRange.Tree` no switch.** Avaliar substituir o descarte
  `_` que hoje representa árvore por um caso explícito, com exceção para um
  valor de enum inválido. O comportamento excepcional ainda será revisado.
- [x] **Registrar o estilo de código do autor antes de novas implementações.**
  Referências indicadas pelo autor: `Rail` e `RailFor`, incluindo suas partes
  em `Base`, `Operations`, `Conversions` e `Syntax`. O autor ressalvou que podem
  existir contradições. Esses arquivos também contêm alterações do assistente;
  não atribuir automaticamente todas as escolhas ao autor. As regras concretas
  ainda precisam ser confirmadas.

## Estado

Nenhum dos ajustes acima foi aplicado ao código. Acrescentar os próximos pontos
neste documento conforme a revisão continuar.

## Observações preliminares de estilo

Hipóteses para validar com o autor, sem criar instruções obrigatórias ainda:

- Separar validação, cálculo e retorno com linhas em branco; evitar comprimir
  uma condição e sua ação na mesma linha.
- Usar retornos antecipados para reduzir aninhamento.
- Usar corpos de expressão e ternários quando a operação é uma transformação
  direta; usar blocos quando há etapas de validação, execução ou efeitos.
- Quebrar condições e cabeçalhos de loops longos em linhas legíveis.
- Aproveitar construções modernas de C# quando combinam com o código existente;
  as alterações locais do satélite usam blocos `extension`.
- Preservar decisões que dependem do contexto. A coexistência de ternários,
  `switch` e guard clauses não estabelece, por si só, uma contradição.

As alterações locais do satélite também foram consultadas como exemplos de
revisão, sem modificá-las. Não inferir uma preferência absoluta por `new()` ou
`new Tipo(...)`, chaves em `if`, ou posição de `using`: há variações e ainda
não existe uma regra confirmada para esses casos.

## Preferências confirmadas pelo autor

- Separar as validações do restante do código com linhas em branco.
- Destacar o último retorno com uma linha em branco antes dele.
- Separar instruções importantes e agrupar instruções semelhantes.
- Quebrar condições compostas por várias condições em linhas distintas.
- Preferir a sintaxe mais recente disponível no projeto para cada recurso,
  incluindo `new()`, `[]`, `field` e blocos `extension`.
- Evitar chaves em blocos que permitem sua omissão, salvo quando a complexidade
  do bloco justifica mantê-las. Não eliminar chaves obrigatórias da linguagem.
- Quebrar assinaturas de métodos longas. O autor quer explorar distribuir também
  modificadores, tipo de retorno, nome e parâmetros genéricos, além dos argumentos.
  O formato exato dessa distribuição ainda está em discussão.

Essas preferências refinam as observações preliminares acima. Ainda não criar um
`AGENTS.md` nem reformatar a implementação durante esta revisão sem solicitação.

## Assinaturas e iteração: preferências confirmadas

- Ao quebrar uma assinatura longa, manter modificadores e tipo de retorno na
  primeira linha; nome do método e parâmetros genéricos na linha seguinte;
  argumentos distribuídos abaixo e cada cláusula `where` em sua própria linha.
  Manter assinaturas curtas compactas quando forem legíveis. Não separar retorno
  do grupo de modificadores por padrão.
- Preferir `foreach` ao percorrer elementos de uma coleção, para destacar os
  elementos em vez de introduzir controle de índice desnecessário. Não usar
  `foreach` como substituição mecânica de toda iteração: percorrer ancestrais
  por `BaseType`, controlar índices ou avançar por estados pode justificar `for`.
  As exceções são orientação técnica contextual, não uma proibição do autor.

Exemplo do formato escolhido para assinaturas longas:

```csharp
public void
    ForTree<TError>(
        Action<ErrorVisibilityTree> configure
    )
    where TError : Error =>
    ConfigureTree(typeof(TError), ErrorRange.Tree, configure);
```

## Organização dos escopos e herança

- [x] Rever `ErrorVisibilityBuilder : ErrorVisibilityRules`. O autor prefere uma
  propriedade `Global`, que deixa explícito o escopo configurado. Avaliar composição
  para que o builder organize os escopos e a construção da política, em vez de
  herdar diretamente a API de regras.
- `ErrorVisibilityRules` também é usada diretamente no callback de `ForController`
  e como base de `ErrorVisibilityTree`. Portanto, não é uma abstração exclusiva do
  builder. Esses usos precisam ser considerados na revisão da estrutura.
- A reutilização dos seletores não exige, por si só, herança. Avaliar o nome e a
  responsabilidade de um objeto de configuração de escopo compartilhado, sem
  apenas mover a mesma complexidade para propriedades e encaminhamentos.

Nenhuma alteração de implementação foi aplicada para estes pontos.

## Leitura das condições de conflito

- [x] Rever `sameRoot`, `startsInside`, `moreSpecificAtSameRoot` e
  `overlapsBlockedRange` em `Build`. A combinação exige reconstruir a regra
  mentalmente e depende da ordem numérica de `ErrorRange`.
- Proposta em discussão: extrair um predicado como `ReopensExcludedRange`,
  separando raízes diferentes (a outra raiz está dentro da seleção excluída?)
  de raízes iguais (árvore inteira bloqueada e seleção exata ou de descendentes
  tentando reabri-la?). Usar casos explícitos do enum em vez de `<`.
- Essa verificação atua depois da detecção de configurações duplicadas
  contraditórias e entre regras do mesmo escopo com comportamentos opostos;
  o nome e o contrato do predicado devem preservar esse contexto.

Proposta apenas anotada; implementação não alterada.

## Escopos de Minimal APIs e custo de resolução

- [x] Incluir configuração local para endpoints e grupos de rotas de Minimal
  APIs na próxima revisão dos escopos. O autor pretende poder usar Minimal APIs;
  regras globais apenas não cobrem esse uso. Definir precedência, agrupamentos
  aninhados e isolamento antes de estabilizar a API de configuração.
- [x] Rever a busca em `VisibilityPolicy`: a implementação atual percorre toda
  a lista de regras para cada ancestral e repete a operação ao procurar contratos
  ancestrais. Ainda não há medição que estabeleça um problema de desempenho.
- Considerar preparar índices imutáveis por escopo e tipo raiz no `Build`, com as
  três modalidades de alcance já organizadas, para eliminar varreduras completas
  e ordenação repetida durante requisições.
- Avaliar cache de resolução somente depois de definir a identidade dos escopos
  de controllers, endpoints e grupos. A chave precisa distinguir o tipo do erro
  e a configuração efetiva. Não guardar instâncias de erros nem HttpContext.
- Preservar as regras e testes de precedência ao trocar a estrutura de consulta;
  medir cenários representativos antes de introduzir otimizações adicionais.

Pontos registrados para a próxima implementação; código não alterado.


## Implementação autorizada em 2026-11-04

O autor concluiu esta rodada de revisão e autorizou aplicar os ajustes. Os trechos
anteriores registram a discussão histórica, não o estado atual. Este arquivo
continua apenas local e não deve entrar nos commits.

- Nomes públicos simplificados para `Visibility*`; `VisibilityScope` substitui
  `ErrorVisibilityRules`. O builder usa composição com `Global`; `VisibilityTree`
  continua uma especialização de escopo, por representar um escopo limitado.
- `IncludesType` e `ContainsSelection` distinguem as verificações. A condição
  redundante foi removida, `Tree` é explícito e enum inválido gera exceção.
- `ReopensExcludedRange` expressa o conflito sem comparar valores numéricos do enum.
- Estilo confirmado aplicado, preservando as alterações locais do autor em commit
  separado. Nenhum AGENTS.md foi criado; as regras continuam nestas notas locais.
- Índices frozen por controller e tipo raiz são preparados na construção; cada
  raiz tem posições explícitas para tipo exato, descendentes e árvore inteira.
- `WithErrorVisibility` configura endpoints e grupos. Precedência: endpoint,
  grupos internos para externos, controller exato e Global. Só ausência de regra
  permite avançar para o próximo escopo. Genérico é uma decisão final nesse lookup.
- Configurações de um mesmo endpoint/grupo não podem ser duplicadas; regras se
  combinam num único callback. Endpoints de grupos distintos e aplicações
  independentes são isolados. Não há cache de resoluções nem estado global estático.
- HTTP mapping, propriedade/serialização e analisador de traduções ausentes
  continuam fora desta etapa. Não foi adicionada promessa de ganho de benchmark.

## Organização e explicação do ASP.NET: 2026-11-07

O autor autorizou reorganizar arquivos e rever a repetição de `Visibility` nos
nomes. Foram preservadas suas alterações locais de assinaturas antes da mudança.

- `Configuration`: `PolicyBuilder`, `RuleScope`, `RuleTree`, `RuleSelection`.
- `Rules`: `RuleBehavior` e os tipos internos `Rule`, `ErrorSelection`, `ErrorRange`.
- `Resolution`: `ErrorPolicy`, `ExposureDecision`, `RuleIndex` (interno).
- `Integration`: extensões de serviços/endpoints e `EndpointScopeMetadata` (interno).
- Namespace público preservado: `FlowOnRails.AspNetCore.Visibility`. Métodos
  `AddFlowOnRailsVisibility` e `WithErrorVisibility` mantidos.
- Nenhuma mudança na precedência, nos índices ou nas decisões de visibilidade.
- Guia de leitura acrescentado em `docs/aspnetcore-endpoint-conventions.md` para
  explicar `IEndpointRouteBuilder`, `IEndpointConventionBuilder`, `EndpointBuilder`
  e `Endpoint`, além dos dois momentos de execução de `WithErrorVisibility`.
- Tipos internos ficam encapsulados; tipos de parâmetros e retornos da API
  fluente continuam públicos por necessidade do contrato. Todos ficam no assembly.

As notas de revisão continuam locais e não devem ser incluídas em commits.


## Planejamento da tradução: 2026-11-07

A pedido do autor, foi criado `docs/plans/aspnetcore-translation.md`, somente local,
para detalhar os contratos, alternativas e testes antes de implementar a segunda
metade. D02 (herança por campo), D04 (identidade/título) e D05/D06 (catálogo e
responsabilidade do SG) são as primeiras decisões propostas para discussão.
Nenhuma mudança de implementação foi feita nesta etapa de planejamento.

- Decisão confirmada durante o planejamento: herança da tradução por campo,
  permitindo omissão explícita (D02). Registrada no plano, sem implementação.


## Primeira implementação da tradução — 2026-11-08

Autorizada pelo autor após o planejamento. A visibilidade e suas duas alterações
locais foram preservadas, sem entrar nos novos commits. Estas notas e os planos
continuam locais, sem commit.

- Núcleo imutável: cadastros exatos, projeção automática/manual, fallback configurável
  por GenericProblem e fábricas por requisição com HttpContext, sem erro oculto.
- Conversões ToHttpResult/ToActionResult para Rail e RailFor<T>; ActionResult no MVC,
  preservando formatters, e RequestServices/ResolveForRequest na execução da falha.
- SG Roslyn 5.0/netstandard2.0: atributos separados, múltiplos ErrorAssembly,
  configuração privada em classe parcial, descoberta limitada aos assemblies
  selecionados, diagnóstico FORHTTP001–008 e projetores tipados.
- Registro público em saída normal; implementação interna em ImplementationSourceOutput.
  Testes provam disponibilidade da API quando o host dispensa a implementação e
  reuso das saídas quando só o corpo de configuração muda.
- Nuance corrigida: membros privados/protegidos inacessíveis não necessariamente
  ocultam a propriedade pública ancestral no ponto da chamada gerada.
- Corrigidos nomes extensos de arquivos gerados e customização no fallback JSON.
- Exemplo em samples/FlowOnRails.AspNetCore.Sample e guia no README do satellite.
- Nove commits locais: 38f3057, 1af1cec, 777ada0, d6c48e1, ae70460,
  50220df, 91cfcb5, a009661, 46e8c11. Sem publicação ou push.

Empacotamento NuGet, herança/sobrescritas de tradução, OpenAPI, omissão condicional
como HideEmptyData, descoberta dinâmica e garantias de Native AOT permanecem fora
desta primeira versão. Status de erro validado entre 400 e 599, decisão de
implementação documentada. Diagnósticos de formato inválido são erros; colisão no
automático direto é warning com omissão. Combinações dinâmicas incompatíveis no
corpo de configuração são rejeitadas ao registrar o catálogo.
