# Planejamento da tradução HTTP de erros

> Implementação inicial concluída em 2026-11-08. Este arquivo preserva o planejamento;
> o contrato implementado e o exemplo executável estão no
> [guia de integração](../../src/FlowOnRails.AspNetCore/README.md).

Data: 2026-11-07. Estado: escopo reduzido confirmado; API em discussão, sem implementação.

Documento local, sem commit. O [rascunho ampliado](aspnetcore-translation-expanded-draft.md)
preserva as alternativas e decisões anteriores; não é a lista de requisitos atual.
Os nomes de API continuam provisórios.

## 1. Recorte confirmado pelo autor

- Preservar a implementação e as regras de visibilidade existentes.
- Manter a ideia de extensões automáticas.
- Limitar cada tradução/projeção a um contrato específico, sem herança automática
  da configuração de projeção para descendentes.
- Trabalhar com tipos fechados: sem parâmetros genéricos em aberto.
- Descobrir pelo SG os tipos derivados de `Error` existentes no conjunto de
  compilação escolhido, sem tentar deduzir os erros possíveis de cada endpoint.
- Usar o nome C# original das propriedades como chave das extensões automáticas,
  equivalente a `nameof`, sem renomeação automática.

Tipo fechado não significa tipo `sealed` nem exige que ele seja instanciável.
Um ancestral abstrato sem parâmetros abertos pode ser um contrato de tradução
quando a visibilidade o seleciona. Um genérico como `ValidationError<Customer>`
é fechado; `ValidationError<>` não é aceito como cadastro de tradução.

## 2. Duas decisões diferentes

A projeção de propriedades e a herança da descrição HTTP são eixos separados.
Restringir a primeira a um contrato não elimina automaticamente a segunda.

**Recorte confirmado para a primeira versão:** cadastro global de uma tradução completa
por tipo fechado exato, com uma projeção automática ou manual. Sem templates de
tradução por árvore, sobrescritas de tradução por controller/endpoint ou mesclagem
de campos nessa versão. Os escopos de visibilidade existentes continuam funcionando.

A escolha anterior D02 (herança por campo com omissão explícita) continua registrada.
O autor confirmou adiar a herança de campos; D02 fica reservada a essa evolução;
não é necessário implementar `Inherit/Set/Omit` em cadastros completos independentes.

## 3. Como respeitar a visibilidade

O tradutor recebe os contratos candidatos da política existente. Ele não faz uma
nova busca independente por ancestrais e não acrescenta candidatos por conta própria.

1. Sem candidato autorizado: problema genérico.
2. Buscar um cadastro exato para cada candidato, na ordem já estabelecida.
3. Selecionar o primeiro cadastro disponível; sem cadastro disponível: genérico.
4. Criar um novo `ProblemDetails` e executar somente a projeção daquele contrato.
5. Entregar o resultado ao escritor HTTP.

Cadastro inválido deve ser rejeitado na configuração, em vez de ser tratado como
ausência de tradução. Essa política é uma proposta a validar na implementação.

Exemplo: `UserNotFound` deriva de `NotFoundError`.

| Contrato escolhido pela visibilidade | Cadastro usado | Propriedades automáticas |
|---|---|---|
| `UserNotFound` | Exatamente `UserNotFound` | Públicas elegíveis desse contrato, inclusive herdadas |
| `NotFoundError` | Exatamente `NotFoundError` | Públicas elegíveis desse ancestral, sem membros adicionais do descendente |
| Genérico | Nenhum | Nenhuma propriedade do erro |

Configurar `NotFoundError` não configura `UserNotFound`. O SG pode descobrir ambos
e gerar projetores independentes; descoberta não concede visibilidade nem define
status HTTP. Se a política autorizar uma
tradução ancestral, o objeto concreto pode ser recebido pelo projetor tipado para
o ancestral. Isso não requer uma tradução específica gerada para o descendente.

## 4. Projeção automática por contrato

Proposta de funcionamento inicial:

- Opt-in no cadastro daquele tipo fechado.
- Ler propriedades públicas de instância com getter acessível, incluindo as herdadas
  pelo contrato; excluir indexadores, estáticas e campos nesta primeira versão.
- Gerar somente o acesso aos membros daquele contrato; não inspecionar o tipo
  concreto em execução para acrescentar propriedades.
- Não expandir recursivamente objetos aninhados em novas extensões. Seus valores
  seguem para o serializador configurado pela aplicação.
- Não habilitar automaticamente a projeção de descendentes.
- Não combinar projeção automática e manual no mesmo cadastro inicialmente.
- Usar o nome original da propriedade como chave, preservando maiúsculas/minúsculas.
  Atributos `JsonPropertyName` da propriedade original não alteram essa chave;
  o projetor está construindo extensões, não serializando o erro inteiro.

A geração controla quais membros são lidos, não a segurança ou serialização de
qualquer valor. Propriedades virtuais seguem o despacho normal de C#.

Projeção manual atende renomeações e formatos especiais inicialmente. Não é
necessária uma API fluente de seletores de membros agora. Na automação, diagnosticar
conflitos com campos reservados; na projeção manual, os nomes e valores escolhidos
ficam sob responsabilidade da aplicação, sem uma validação geral extra da biblioteca.

O C# garante nomes de propriedades, mas permite membros herdados ocultados com
`new` e propriedades chamadas `status`, `type` etc. As extensões ficam no mesmo
nível dos campos básicos, por `[JsonExtensionData]`. Isso segue o modelo extensível
da RFC, não uma limitação que impeça valores aninhados: uma extensão `data` poderia
conter um objeto. O autor confirmou o formato direto por padrão e a opção
`UseDataField()` para agrupar as propriedades automáticas em `data`.
O agrupamento elimina conflitos com os
campos básicos, sem resolver por si só nomes repetidos entre membros do erro.

Para membros ocultados, seguir o acesso normal de C# no contrato selecionado,
conforme aceito pelo autor: gerar uma única atribuição por nome. Um projetor tipado
para o descendente acessa o membro que ele expõe; um projetor tipado para o ancestral
acessa o membro desse contrato, sem casts para copiar separadamente os ocultados.
Isso vale para `record class`, incluindo os derivados do `abstract record Error`.

`override` preserva uma única propriedade virtual e seu despacho: mesmo no projetor
ancestral, o getter pode executar a implementação sobrescrita pelo tipo concreto.
`with` cria uma cópia com alterações, preservando o tipo concreto e, por padrão,
copiando referências superficialmente. Não altera os membros selecionáveis pelo
contrato do projetor. Nenhuma dessas construções exige duas entradas de mesmo nome.
[Override](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/override),
[with](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/operators/with-expression).

Diagnosticar conflito com campos reservados. Chaves são comparadas
ordinalmente, preservando o nome;
`Status` não é a mesma chave JSON que `status`.
[ProblemDetails no ASP.NET 10](https://github.com/dotnet/aspnetcore/blob/v10.0.0/src/Http/Http.Abstractions/src/ProblemDetails/ProblemDetails.cs),
[ocultação de membros em C#](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/new-modifier).

O autor confirmou warning para colisões no automático, com omissão do membro
conflitante se a aplicação continuar a ser compilada/executada. Um diagnóstico de
compilação contextualizado é viável quando o contrato/modo
automático estiver identificado estaticamente. Não impedir projeção manual de um
erro apenas porque ele possui um nome reservado que o callback não irá expor.
Se a habilitação do automático existir somente em callback dinâmico do builder,
o SG não pode decidir esse uso executando o callback: validar o conflito na
construção da configuração, ou escolher uma declaração estática do modo automático.
No formato `data`, os nomes básicos dentro desse objeto não conflitam com o problema.
Ausência de campos opcionais, como detail e instance, não caracteriza colisão nem
exige warning. Recomendações de nomes da RFC não devem ser tratadas como proibições
que eliminem propriedades válidas. O diagnóstico deve indicar projeção manual ou
`UseDataField()` como alternativas.

Omissão significa não emitir um membro, não ausência de nome no código C#.
Para projeção manual, não inserir uma chave omite o membro; inserir `null` gera
um valor JSON null no comportamento padrão de extensões do System.Text.Json 10.
`DefaultIgnoreCondition` para propriedades não remove automaticamente entradas
nulas desse dicionário. Decisão do autor: incluir os membros elegíveis mesmo com
valor null, sem nova opção de omissão nesta primeira versão. O gerador poderia
emitir um teste de null executado em runtime; manter null é uma escolha de contrato,
não uma impossibilidade técnica de omiti-lo em código gerado.
[Escrita de dicionários no System.Text.Json 10](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.Text.Json/src/System/Text/Json/Serialization/Converters/Collection/DictionaryDefaultConverter.cs).

Um nome vazio é permitido pela gramática JSON, embora não seja útil para nosso
contrato. A RFC recomenda nomes de extensão com letra inicial, letras/dígitos/underscore
e pelo menos três caracteres; são recomendações, não proibições de JSON.
Não rejeitar `Id` ou outros nomes C# válidos apenas por essas recomendações.
A biblioteca não impõe validação geral de nomes no manual; a escolha fica com a
aplicação. No automático, manter nomes originais e diagnosticar conflitos.
[RFC 8259, seção 4](https://www.rfc-editor.org/rfc/rfc8259.html#section-4),
[RFC 9457, seção 4](https://www.rfc-editor.org/rfc/rfc9457.html#section-4).

## 5. O que deixa de ser necessário neste recorte

Na projeção automática:

- Resolver configurações de automação herdadas por famílias. A descoberta de
  derivados continua, conforme a intenção do autor; seu alcance é uma decisão separada.
- Definir precedência entre automação global, por família e por descendente.
- Resolver famílias genéricas abertas e seus fechamentos possíveis.
- Decidir de qual ancestral herdar ajustes de propriedades.

Se a proposta de cadastros completos exatos também for adotada:

- Mesclar campos e omissões entre árvores e escopos de tradução.
- Definir identidade compartilhada versus identidade própria por descendente.
- Combinar convenções herdadas, campos locais e projeções de extensões herdadas.
- Compartilhar a identidade dos escopos entre dois sistemas de configuração.

Uma mesma URI explícita ainda pode ser usada em cadastros diferentes. A biblioteca
não precisa de um mecanismo de herança de identidades para permitir isso.

## 6. Decisões que permanecem

| Questão | Proposta para discutir |
|---|---|
| API pública | Registro próprio de tradução e configuração por tipo exato; exemplo em aspnetcore-translation-api.md, ainda provisório |
| Descoberta pelo SG | Projeto atual e assemblies de domínio indicados pelo autor, confirmados; escolher a declaração estática dessa seleção |
| Campos básicos | Status obrigatório na configuração; demais campos opcionais e defaults conforme seção 6.1, confirmados |
| Projeção | Formatos direto/data, manter null e warning com omissão confirmados; validar exclusividade dos modos no exemplo |
| Escrita HTTP | Integrar com as opções da aplicação e testar o comportamento quando o writer não aceitar o formato |

O SG usa os símbolos disponíveis na compilação para identificar herança de `Error`.
Não precisa analisar os retornos possíveis dos endpoints. Descobrir um erro não
significa expô-lo, habilitar seu modo automático ou definir sua descrição HTTP.
Não tentar enumerar todos os fechamentos possíveis de genéricos abertos.

Alcance confirmado: tipos do projeto atual e assemblies de domínio indicados.
Tratar contratos inacessíveis ao código gerado. Não prometer descoberta
ilimitada de referências transitivas ou de tipos carregados depois da compilação.
Isso pode ser uma escolha por assembly, sem exigir uma lista manual de cada erro.

O guia Roslyn desaconselha varredura geral por herança indireta pelo custo na IDE.
A descoberta desejada é possível, mas o desenho precisa limitar o alcance e validar
esse custo; não chamar a implementação de incremental só por usar
`IIncrementalGenerator`. A seleção estática por assembly/marker na camada HTTP é
uma alternativa técnica a avaliar, sem exigir atributos HTTP no domínio.
[Guia do Roslyn](https://github.com/dotnet/roslyn/blob/main/docs/features/incremental-generators.cookbook.md#do-not-scan-for-types-that-indirectly-implement-interfaces-indirectly-inherit-from-types-or-are-indirectly-marked-by-an-attribute-from-an-interface-or-base-type).

### 6.1. Campos segundo o protocolo e escolhas da biblioteca

A RFC permite omitir os cinco campos básicos. `type` ausente significa
`about:blank`; `status`, quando presente, deve coincidir com a resposta HTTP.
Para `about:blank`, recomenda o título da frase HTTP correspondente.
[RFC 9457, seções 3.1 e 4.2.1](https://www.rfc-editor.org/rfc/rfc9457.html#section-3.1).

Decisão para o cadastro: status obrigatório; type opcional com default
`about:blank`; title opcional (frase HTTP nesse default); detail e instance
ausentes até configurados. Para identidade própria, título explícito recomendado.
Não introduzir título de classe automaticamente sob `about:blank`.

O status exigido é uma decisão de configuração da biblioteca, não um requisito
de presença do campo JSON pela RFC. Reutilizar o mesmo valor na resposta e no corpo.
Os membros básicos null de `ProblemDetails` são omitidos pelo serializador padrão;
isso não implica omitir valores null de `Extensions`. O escritor ASP.NET pode
preencher defaults; validar o resultado efetivo na etapa de integração.

Adiar convenções de códigos/links/títulos, conversor completo de `ProblemDetails`,
API de inspeção detalhada e analisador de cobertura de árvores. Diagnósticos básicos
do cadastro e do código gerado continuam necessários.

### 6.2. Geração durante edição versus build

O autor propôs executar a geração apenas no build. Isso permanece uma intenção
a avaliar; não é o comportamento padrão garantido de um source generator.
O host pode ser a IDE ou o compilador de linha de comando. A IDE usa o código
gerado na análise, disponibilidade de símbolos e diagnósticos, mesmo sem executar
a aplicação. A frequência concreta de execução é do host; não afirmar que o gerador
inteiro necessariamente roda em toda tecla. O pipeline incremental permite reuso.

`RegisterImplementationSourceOutput` declara saídas sem impacto semântico na análise
do código consumidor, permitindo ao host ignorá-las na edição. A documentação não
garante que todo host vá ignorá-las. Avaliar esse mecanismo para projetores internos,
mantendo disponíveis os contratos e pontos de registro que a análise precisa ver.
Essa opção não transforma qualquer varredura em trabalho restrito ao build.
[Roslyn: pipeline e saídas](https://github.com/dotnet/roslyn/blob/main/docs/features/incremental-generators.md#outputting-values).

Proposta atual após a discussão: usar `RegisterImplementationSourceOutput` para
implementações internas compatíveis com esse contrato e deixar o agendamento a
cargo do host. Não planejar uma integração própria com MSBuild apenas para impor
execução exclusiva no build. Continuar evitando trabalho desnecessário na descoberta.

## 7. Próxima entrega proposta

Validar o desenho com três casos, antes de ampliar a API:

1. Um erro com cadastro exato e extensões automáticas.
2. Um erro com cadastro exato e extensões manuais.
3. Um erro concreto cuja visibilidade seleciona um ancestral cadastrado, comprovando
   que propriedades adicionais do descendente não são projetadas.

Verificar também: genérico para erro oculto/sem cadastro; getters não executados
quando não selecionados; colisões; tipos fechados em assembly referenciada;
configuração imutável; opções JSON da aplicação; resposta HTTP efetiva.

Nenhuma alteração no código de visibilidade ou na biblioteca base faz parte desta etapa.

## 8. Registro de decisões

- D02, anterior: herança por campo com omissão explícita aprovada; não implementada.
- Recorte confirmado em 2026-11-07: visibilidade preservada; automação de extensões
  por contrato específico, sem herança da automação por descendentes; tipos fechados.
- Continuação em 2026-11-07: intenção de descobrir os tipos derivados de `Error`,
  sem inferir erros de endpoints; chaves automáticas iguais ao nome C# da propriedade.
  Alcance da descoberta ainda aberto; lista explícita por tipo deixa de ser a proposta principal.
- Sugestões em discussão: erro de compilação para colisões conhecidas estaticamente;
  execução da geração somente no build. Registradas as condições de viabilidade e
  a alternativa `RegisterImplementationSourceOutput`, sem promessa de supressão na IDE.
- Comportamento de ocultação aceito em 2026-11-07: respeitar o acesso C# do contrato
  selecionado e emitir uma atribuição por nome, sem proibir `new` ou copiar também
  o membro ocultado. `override` mantém despacho virtual; `with` não muda a seleção.
- Projeção manual: responsabilidade por chaves/valores escolhidos fica com o autor;
  o diagnóstico automático não deve impor restrições gerais à tradução manual.
- Confirmado pelo autor: herança de campos adiada; descoberta no projeto atual e
  assemblies de domínio indicados; saída direta por padrão com `UseDataField()`
  opcional; warning e omissão para colisões automáticas; status obrigatório e demais
  campos opcionais com os defaults discutidos.
- Null na projeção automática: manter valores null confirmado. Esclarecido que
  código gerado pode incluir condições avaliadas durante a execução.
- Preferência do autor: configuração de tradução separada da visibilidade. Rascunho
  proposto em [aspnetcore-translation-api.md](aspnetcore-translation-api.md).
- Atributos para status sugeridos pelo autor. O autor considerou desagradável
  separar atributos de assembly do corpo de configuração. O rascunho atual propõe
  atributos em métodos agrupados numa classe parcial da camada HTTP, ainda em discussão.
- Opção futura de omissão como `HideEmptyData` anotada, explicitamente adiada.
  Manter null nesta etapa; a semântica de "empty" será decidida apenas se houver uso.
- Descoberta detalhada no rascunho: assembly atual e assemblies indicadas na classe
  de configuração, usando símbolos da compilação, sem inferir retornos de endpoints
  nem conceder visibilidade por descoberta. Sintaxe da declaração ainda provisória.
- O autor confirmou múltiplos `ErrorAssembly` e considerou adequada em princípio
  a classe de configuração com métodos. Markers separados `AutomaticExtensions`
  e `UseDataField` incorporados à proposta, em lugar de propriedades booleanas.
- Contrato/chamada dos métodos detalhados no rascunho: descoberta pelo atributo,
  nome livre, chamada direta via parte gerada da classe na construção do cadastro;
  proposta de erros para declarações inválidas e warning para omissão automática.
- Uso no endpoint detalhado em [aspnetcore-endpoint-results.md](aspnetcore-endpoint-results.md):
  proposta de IResult comum, conversões ToOk/ToNoContent/ToCreatedAtRoute e resolução
  da falha por RequestServices + ResolveForRequest na execução com HttpContext.
  Formas exatas dos helpers e default do problema genérico ainda em discussão.
- Revisão em 2026-11-08: autor confirmou default genérico 500 e solicitou definição
  genérica configurável. Questionou restringir a saída a IResult; proposta revista
  inclui um caminho MVC próprio e conversões gerais de sucesso. Sintaxe ainda aberta.
- Em 2026-11-08 o autor aprovou em princípio as conversões gerais ToHttpResult /
  ToActionResult como base, dispensando reproduzir cada helper ASP.NET. Confirmou
  GenericProblem configurável junto dos mapas. Detalhes das assinaturas, contexto
  por ocorrência e writers ficam para consolidação no protótipo, sem novos recursos.
- Confirmados: ToActionResult devolve ActionResult; RailFor<T> recebe fábrica de
  sucesso com T e Rail recebe fábrica sem argumento, nos dois caminhos de saída.
  Fábricas do genérico com HttpContext foram explicadas com traceId por requisição;
  a assinatura do GenericProblemBuilder continua proposta, não aprovação presumida.
