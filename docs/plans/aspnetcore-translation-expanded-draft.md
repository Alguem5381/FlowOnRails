# Rascunho anterior — escopo ampliado, histórico

Este arquivo preserva a discussão anterior. O plano ativo está em
[aspnetcore-translation.md](aspnetcore-translation.md). As propostas deste rascunho
não são requisitos da versão reduzida.

# Planejamento da tradução HTTP de erros

Data: 2026-11-07. Estado: em revisão; herança por campo com omissão explícita aprovada (D02).

Este documento não autoriza implementação nem fecha nomes da API. As alternativas
abaixo precisam de decisões antes das respectivas etapas. O documento fica local,
sem commit, seguindo a preferência adotada para os materiais de revisão.

## Como revisar este plano

Começar pelo quadro de decisões (item 3) e pelos itens 5, 6 e 9. Eles tratam das
três escolhas que mais mudam a arquitetura: herança por campo, identidade do
problema e contrato do gerador. Os demais itens detalham consequências, testes e
etapas; não precisam ser decididos todos na mesma conversa.

Nenhuma alternativa foi considerada aprovada só por ser a proposta recomendada.

## 1. Objetivo e fronteiras

Transformar o contrato autorizado pela visibilidade em `ProblemDetails`, permitindo:

- Descrição HTTP herdada de famílias de erros.
- Projeção de propriedades gerada ou explícita.
- Convenções opcionais para títulos e identificadores.
- Sobrescritas globais, por controller, grupo e endpoint.
- Inspeção da configuração efetiva e diagnósticos úteis.

A base FlowOnRails continua sem conhecer HTTP. A visibilidade seleciona contratos;
a tradução monta o problema; o escritor HTTP serializa e envia a resposta. Gerar
acesso a propriedades não garante que todo valor contido nelas seja serializável.

Ficam fora da primeira implementação: OpenAPI, localização completa, inferência de
status pelo nome da classe, tradução automática de exceções para erros de domínio,
novas operações na biblioteca base e promessa de Native AOT sem testes específicos.
Os adaptadores de sucesso como `ToOk` e `ToCreatedAtRoute` virão depois do tradutor.

## 2. O que existe hoje e onde o tradutor se encaixa

Código já existente:

- `Configuration/PolicyBuilder`: configuração global/controllers e validação.
- `Resolution/ErrorPolicy`: visibilidade por requisição ou tipo/controller.
- `Resolution/ExposureDecision`: comportamento e contratos candidatos ordenados.
- `Resolution/RuleIndex`: índice frozen por raiz, com posições exata/descendentes/árvore.
- `Integration/EndpointScopeMetadata`: escopos de endpoints e grupos.

Algoritmo proposto, sem implementar:

1. Consultar `ErrorPolicy` usando a requisição atual.
2. Se não houver candidatos autorizados, produzir o problema genérico.
3. Para cada contrato candidato, do mais próximo ao mais distante:
   - Resolver a descrição HTTP efetiva daquele contrato.
   - Verificar se existe uma tradução aplicável e completa.
   - Escolher o primeiro contrato traduzível conforme D03.
4. Criar um `ProblemDetails` novo para a ocorrência.
5. Avaliar fábricas de valores e projetar somente o contrato escolhido.
6. Entregar o objeto ao escritor HTTP definido em D13.

Nenhuma configuração de tradução concede visibilidade. Um tradutor registrado para
um descendente não pode reabri-lo quando a decisão exige genérico ou ancestral.
O objeto de saída é novo por ocorrência; não guardar `ProblemDetails` mutável em
singleton. Índices e descritores podem ser compartilhados, os valores dos erros não.

### Caso importante: herança da configuração não é herança da exposição

```csharp
public abstract record NotFoundError(string Resource) : Error;

public sealed record UserNotFound(Guid UserId)
    : NotFoundError("user");
```

| Visibilidade | Descrição registrada | Projeção permitida |
|---|---|---|
| Própria de `UserNotFound` | Template herdável de `NotFoundError` | Contrato de `UserNotFound`, incluindo membros herdados |
| Ancestral `NotFoundError` | Mapeamento de `NotFoundError` | Somente contrato de `NotFoundError` |
| Genérico | Qualquer mapeamento | Sem propriedades do erro |

## 3. Decisões que mais afetam o desenho

| ID | Questão | Proposta inicial | Alternativa / consequência |
|---|---|---|---|
| D01 | Como reunir visibilidade e tradução? | Uma fachada HTTP com dois componentes separados; reaproveitar o núcleo atual | Dois registros independentes mudam menos a API atual, mas precisam compartilhar a identidade dos escopos |
| D02 | Como herdar campos entre tipos e escopos? | **Aprovado:** resolver por campo, com estados herdar/definir/omitir | Substituir o mapeamento inteiro é mais simples, mas exige repetir campos |
| D03 | Quando um candidato é traduzível? | Sem mapeamento: tentar próximo candidato; mapeamento inválido: erro de configuração | Tratar inválido como ausente pode mascarar configurações quebradas |
| D04 | Como manter identidade e título coerentes? | Identidade compartilhada herda título da definição; identidade própria permite título próprio | Gerar título concreto sob uma identidade compartilhada torna o significado inconsistente |
| D05 | Como o SG conhece os contratos? | Catálogo explícito na camada HTTP, com raízes/assemblies escolhidos | Tentar interpretar qualquer builder C# limita a API e não resolve configuração dinâmica |
| D06 | Automação física ou seleção em execução? | Gerar projetores possíveis; modo efetivo escolhe qual usar | Prometer que todo manual remove fisicamente o código gerado exige restrições estáticas adicionais |
| D07 | Automático versus explícito para propriedades? | Explícito por padrão; opt-in global/família/contrato e substituição manual | Automático por padrão reduz configuração, ampliando o efeito de adicionar propriedades |
| D08 | Como combinar nomes e omissões de propriedades? | Seletores de membros tipados e precedência determinística | Strings simplificam a implementação, mas perdem verificação de renomeações |
| D09 | Como automatizar títulos? | Texto do contrato que define a identidade, preservando siglas e sufixo `Error` | Remover sufixo, números e siglas exige convenção adicional definida |
| D10 | Quem é responsável pelos valores complexos? | Aplicação/conversores JSON; o SG controla membros, não decide sensibilidade | Restringir tipos automaticamente impediria usos legítimos já discutidos |
| D11 | Fábricas, getters e conversores podem falhar? | Propagar falhas de execução; nunca convertê-las silenciosamente em erro de domínio | Fallback genérico só é viável antes de começar a resposta, com uma política explícita |
| D12 | Como inspecionar a resolução? | Explicação por tipos/configuração sem avaliar erro; tradução de teste separada | Uma API única de preview poderia executar getters sem deixar isso claro |
| D13 | Como escrever a resposta? | Integrar com `IProblemDetailsService`, definindo fallback se nenhum writer aceitar | Writer próprio controla mais, mas duplica comportamentos do ASP.NET |
| D14 | Qual a garantia do analisador? | Diagnósticos estáticos para o catálogo; validação em execução para configuração dinâmica | Não é possível garantir cobertura de todos os caminhos de builders arbitrários |

Os nomes desta tabela e dos exemplos são provisórios. Prioridade para decidir:
D02 (herança), D04 (identidade) e D05/D06 (limites do gerador).

## 4. Campos do problema e omissão

A RFC 9457 define `type`, `title`, `status`, `detail` e `instance`. Dados adicionais
podem ser extensões. O status no corpo deve acompanhar o status HTTP efetivo;
`title` resume o tipo, `detail` explica a ocorrência e `instance` identifica a
ocorrência. `about:blank` representa apenas a semântica do status e recomenda seu
título correspondente. [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457.html).

Proposta de configuração da biblioteca:

| Configuração | Origem possível | Política proposta |
|---|---|---|
| Status HTTP | Constante herdável | Obrigatório para tradução específica; decidir se limitar a 400–599 |
| Identidade `type` | URI explícita ou convenção de URI configurada | Nunca derivar silenciosamente da classe; distinguir identidade compartilhada/própria |
| Título | Literal, fábrica ou convenção habilitada | Vincular à definição de identidade |
| Detalhe | Literal/fábrica por erro e contexto | Ausente até ser configurado; nunca `ToString()` automático |
| Ocorrência `instance` | Fábrica por contexto | Sem copiar query string automaticamente |
| Código da aplicação | Extensão estável, por exemplo `code` | Diferente do status HTTP; automação é outra opção, não consequência do título |
| Links adicionais | Extensão `links` definida pela aplicação | Distinguir de `type` e `instance`; formato precisa de decisão |
| Dados do erro | Projetor automático ou explícito | Sempre limitado ao contrato autorizado |

Estado por campo: `Inherit`, `Set(source)` e `Omit`.

- Ausência de configuração significa herdar, não limpar.
- Omissão explícita interrompe a busca daquele campo.
- Não permitir omitir o status de uma tradução específica.
- Para extensões, omissão por chave também impede que uma configuração herdada a
  reintroduza. Uma definição mais local pode reintroduzi-la intencionalmente.
- Distinguir fábrica retornando `null` de `Omit`: proposta é rejeitar null em campos
  obrigatórios e omitir em opcionais, sem continuar a herança depois de executar.

Ainda decidir quais campos opcionais podem ser obrigatórios no modo estrito.

## 5. Herança por campo e precedência — D02

Ordem dos escopos: endpoint, grupos internos para externos, controller exato, global.
Dentro de cada escopo: raiz aplicável mais próxima; tipo exato, descendentes, árvore.

**Decisão do autor:** herdar por campo, com omissão explícita. Alterar só o título
não substitui o mapeamento inteiro.

Detalhamento proposto: cada campo procura sua primeira definição explícita nessa ordem.
Uma regra que só define título deixa os outros campos continuarem a busca.
Não reutilizar a resolução atual de visibilidade como se ela já implementasse essa
mesclagem: visibilidade escolhe uma regra inteira; tradução combina campos.

`For<T>` é exato. `ForTree<T>` e `ForDescendantsOf<T>` autorizam herança de templates
para os tipos do conjunto. Não herdar implicitamente um registro exato para filhos.
A herança de descrição não acrescenta novos candidatos à decisão de visibilidade.

Exemplo para decidir:

| Origem | Configuração |
|---|---|
| Global / árvore NotFound | Status 404, identidade compartilhada, título A, detalhe D |
| Controller / UserNotFound | Título B, omitir detalhe |
| Endpoint / UserNotFound | Extensão extra E |
| Resultado proposto | 404, identidade herdada, título B, sem detalhe, extensão E |

A alteração do título B exige verificar D04: se continua a mesma identidade,
o título precisa continuar descrevendo o mesmo problema. Diferentes idiomas são
um caso de localização, não uma identidade diferente.

Conflitos no mesmo nível para o mesmo campo/chave são erro de configuração.
Configurações repetidas equivalentes não dependem da ordem das chamadas. Não usar
igualdade de delegates para decidir equivalência de fábricas; rejeitar múltiplas
definições do mesmo slot ou exigir uma única definição naquele nível.

### Convenção padrão versus pedido explícito de convenção

Uma convenção global padrão só preenche campo sem valor configurado/herdado.
Uma chamada local como `TitleFromTypeName()` seria `Set(Convention)`, um pedido
explícito, e poderia substituir um literal herdado. Isso difere de simplesmente
habilitar convenções nos defaults. Confirmar essa distinção antes de fechar a API.

## 6. Identidade compartilhada ou por contrato — D04

Dois modelos possíveis para a mesma família:

- **Compartilhada:** todos os contratos usam uma URI e um título de definição.
  A projeção de dados pode variar, se isso fizer parte do contrato público escolhido.
- **Própria:** cada contrato autorizado tem identidade própria, explícita ou gerada
  por uma convenção de URI que o usuário habilitou. Pode ter título convencional próprio.

Proposta: uma URI literal configurada na família significa compartilhada. Uma
convenção explícita por contrato significa identidade própria. Não deduzir isso
apenas do modo de projeção de propriedades.

Renomear uma classe pode mudar seu título convencional. Se a identidade/código
forem derivados do nome por opt-in, o efeito da renomeação também deve ficar explícito.
Tipos com mesmo nome em namespaces distintos podem ter títulos iguais, mas não
podem gerar identidades conflitantes sem diagnóstico.

## 7. API ilustrativa para discutir, não implementar ainda

Os exemplos omitem o registro em DI até decidir D01. Eles não são APIs existentes.

```csharp
translations.DefaultProperties = PropertyMapping.Explicit;
translations.DefaultTitle = TitleConvention.FromTypeName;

translations.Global.ForTree<NotFoundError>(problem =>
{
    problem.Status(404);
    problem.Type("https://example.com/problems/not-found");
    problem.Title("Recurso não encontrado");
    problem.Detail(error => $"O recurso {error.Resource} não existe.");

    problem.Properties.Automatic();
});

translations.Global.For<UserNotFound>(problem =>
{
    problem.Properties.Ignore(error => error.InternalReference);
    problem.Properties.Rename(error => error.UserId, "id");
});

translations.ForController<UsersController>(controller =>
{
    controller.For<UserNotFound>(problem => problem.OmitDetail());
});
```

O exemplo pressupõe propriedades correspondentes no contrato de `UserNotFound`.
Campos não redefinidos herdam. Os ajustes de propriedades herdam o modo automático
da família. O nome `Type` continua em discussão: pode confundir identidade do
problema com `System.Type`; alternativas incluem `ProblemType` ou `Identity`.

Modo manual de extensões, mantendo a descrição HTTP herdada:

```csharp
translations.Global.For<UserNotFound>(problem =>
{
    problem.Extensions((error, extensions) =>
    {
        extensions["id"] = error.UserId;
    });
});
```

Proposta: esse callback substitui a projeção automática e as extensões herdadas
para aquele conjunto de dados. Metadados padrão, como um `code` configurado, só
continuam se o contrato distinguir esses metadados da projeção dos dados. A decisão
sobre substituir todas as extensões ou apenas os dados precisa ser confirmada.

Conversor completo, em API separada, assume a montagem de `ProblemDetails` e não
é equivalente a configurar `Extensions`. Definir se ele ignora todos os campos
herdados ou recebe um problema já preenchido. Proposta: substituição total explícita,
com validação do status e respeito à escolha prévia de contrato.

## 8. Projeção automática e ajustes — D07, D08, D10

Proposta para a lista inicial de membros:

- Propriedades públicas de instância com getter acessível.
- Incluir propriedades herdadas pelo contrato selecionado.
- Excluir indexadores, propriedades estáticas e membros sem getter acessível.
- Não incluir campos na primeira versão.
- Não ler propriedades adicionais do tipo concreto quando o contrato é ancestral.
- Getters são avaliados uma vez por propriedade emitida, somente depois de aplicar
  omissões e substituições. Uma propriedade ignorada não deve ter seu getter executado.

Propriedades virtuais ainda executam sua implementação normal em C#. A seleção
controla membros, não prova que seus valores são seguros. Objetos aninhados ficam
sob responsabilidade da aplicação e do serializador, como já discutido.

Nome proposto: rename explícito > `JsonPropertyName` existente > convenção
configurada > nome C#. O serializador possui políticas separadas para propriedades
e chaves de dicionários; não assumir que camelCase global transformará as chaves
que o projetor cria em Extensions.
[Opções de nomes JSON](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/customize-properties).

Pontos para decidir:

- Honrar `JsonIgnore`? Proposta: sim; não obrigar o domínio a usar atributos novos.
- Honrar condições de omissão de null/default? Proposta: definir uma política
  explícita de projeção e testar a interação com as opções JSON reais.
- Membro oculto por `new` ou colisões após renomeação: preferir diagnóstico a
  sobrescrita silenciosa; contrato ancestral continua selecionando seus membros.
- Colisões com `type`, `title`, `status`, `detail`, `instance` e metadados configurados:
  rejeitar antes da escrita. Renomeação ou projeção manual resolve a ambiguidade.
- Modo manual com `Ignore/Rename` automático simultâneo: rejeitar a combinação,
  em vez de aceitar chamadas sem efeito.

Seletores como `Ignore(error => error.Member)` precisam de um contrato técnico:
`Expression<Func<...>>` validado na configuração ou um descritor gerado de membro.
Um delegate comum não revela, de forma confiável, qual propriedade o usuário quis
selecionar. Aceitar somente acesso simples a propriedade, não executar o seletor
para descobrir o nome. `nameof`/strings é uma alternativa mais simples a avaliar.

## 9. O papel preciso do gerador — D05, D06

Geradores incrementais produzem código na compilação e podem reutilizar resultados
intermediários. Eles não executam o startup da aplicação nem avaliam qualquer
configuração dinâmica de builder.
[Roslyn](https://raw.githubusercontent.com/dotnet/roslyn/main/docs/features/incremental-generators.md).

Proposta: um catálogo declarado na camada HTTP indica as raízes e os assemblies
nos quais procurar contratos acessíveis. Não adicionar referência ASP.NET ao domínio.
Uma forma de declaração a avaliar seria um atributo num catálogo parcial da API;
outra seria um arquivo adicional de configuração do gerador. Não analisar todo
C# de `Program.cs` como se fosse uma linguagem declarativa fechada.

O SG geraria:

1. Descritores dos contratos conhecidos, inclusive ancestrais abstratos projetáveis.
2. Nome de apresentação convencional por contrato.
3. Projetores tipados que leem os membros elegíveis daquele contrato.
4. Registro explícito dos projetores no catálogo, sem module initializer global.
5. Diagnósticos sobre contratos inacessíveis e membros não suportados.

Em execução, a configuração escolhe usar o projetor ou o callback explícito.
Projetores podem existir sem ser executados. Uma configuração manual em um escopo
não impede que outro escopo use a projeção automática do mesmo contrato.

Se o autor quiser que certos tipos não tenham projetor fisicamente gerado, será
necessária uma exclusão estática no catálogo. Isso é diferente de desligar o modo
automático em uma configuração que só será conhecida em execução.

Limites para explicitar:

- Tipos adicionados por plugins depois da compilação não ganham projetores sozinhos.
- Listar quais assemblies entram no catálogo; referências transitivas não significam
  autorização para publicar todos os erros delas.
- Tipos internos da assembly consumidora podem ser acessíveis ao código gerado;
  tipos privados aninhados ou internos de outras assemblies podem não ser.
- Famílias genéricas abertas têm infinitos contratos fechados possíveis. Definir
  se v1 aceita apenas contratos fechados conhecidos, com registro explícito dos demais.
- Nenhum fallback por reflexão para copiar propriedades sem autorização explícita.
- Se faltar projetor no modo automático, diagnosticar; não produzir uma tradução
  incompleta silenciosamente, conforme a política escolhida em D03/D14.

A declaração estática do catálogo é, hoje, a principal decisão pendente para o SG.

## 10. Títulos e outras convenções — D09

Proposta de exemplos de saída:

| Contrato | Título |
|---|---|
| `NotFoundError` | `Not Found Error` |
| `UserNotFoundError` | `User Not Found Error` |
| `HTTPTimeoutError` | `HTTP Timeout Error` |

Manter o sufixo `Error` por padrão, como no exemplo do autor. Separar palavras sem
traduzir o idioma. Definir os casos com dígitos, siglas, Unicode, genéricos e tipos
aninhados antes de fixar o algoritmo; usar resultados determinísticos por contrato.

Não reaproveitar automaticamente o título como código, identidade ou mensagem de
ocorrência. Essas convenções têm efeitos diferentes e opções separadas. Uma URI
base mais um código estável pode evitar repetir links; a relação entre código e
identidade precisa ser validada, não inferida só do nome humanizado.

## 11. Execução, contexto e escrita HTTP — D11, D13

Separar três serviços conceituais (nomes ainda provisórios):

- Catálogo: metadados e projetores gerados/registrados.
- Tradutor: combina visibilidade, configuração e valores da ocorrência.
- Escritor: aplica a resposta HTTP e serializa.

A configuração e seus índices são singleton/imutáveis. Fábricas que dependem da
requisição recebem um contexto limitado ou o HttpContext no momento da execução.
Não capturar serviços scoped em delegates guardados no singleton. Decidir se as
fábricas são síncronas na primeira versão; proposta: sim, sem I/O escondido na
tradução. Necessidades assíncronas podem justificar uma API posterior.

Getters, callbacks e conversores JSON podem lançar exceções. O plano não prevê
tratá-las como erros de domínio. Se a resposta já começou, não prometer substituí-la
por um problema genérico. Cancelamento da requisição continua cancelamento.

O ASP.NET fornece `IProblemDetailsService`; sua escrita pode não aceitar determinado
formato negociado. Definir a alternativa para esse caso e testar customizações da
aplicação, content type e status efetivo.
[Integração ASP.NET](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling-api?view=aspnetcore-10.0).

Gerar o projetor não gera automaticamente metadados JSON para todo objeto aninhado.
Não anunciar suporte a trimming/Native AOT apenas por não usar reflexão para ler
as propriedades do erro. Isso exige testar o escritor e os tipos de valores usados.

## 12. Diagnósticos e inspeção — D12, D14

Separar validação de configuração, diagnóstico estático e falha em execução:

| Caso | Momento proposto |
|---|---|
| Status ou URI inválidos, campos conflitantes no mesmo nível | Construção da configuração |
| Colisão de nomes de propriedades conhecida pelo catálogo | Geração/validação do catálogo |
| Contrato estático automático sem projetor acessível | Diagnóstico do gerador |
| Contrato autorizado sem mapeamento no conjunto estaticamente conhecido | Analisador, com aviso para configuração dinâmica |
| Caso deliberadamente genérico | Sem aviso de tradução ausente |
| Getter, fábrica ou conversor lança | Execução, preservando a exceção |
| Tipo novo que não consta no catálogo | Regra explícita de fallback/validação, sem reflexão automática |

A explicação de resolução deveria mostrar, sem instanciar um erro:

- Escopo e regra de visibilidade escolhidos.
- Candidatos permitidos e qual mapeamento seria selecionado.
- Origem de cada campo: endpoint, grupo, controller, global, ancestral ou convenção.
- Propriedades incluídas, ignoradas, renomeadas ou manuais.
- Campos incompletos e motivo do fallback genérico.

Não avaliar getters/fábricas nessa inspeção. Um helper de teste separado pode
traduzir uma instância para conferir seus valores e, portanto, executar código.
Nenhum endpoint HTTP de diagnóstico é criado automaticamente.

## 13. Organização prevista dos projetos

Manter o runtime no projeto `FlowOnRails.AspNetCore`, com uma área de tradução
separada da área de visibilidade. Compartilhar seleções e identidade de escopos
quando o modelo permitir; não copiar a lógica de precedência em várias classes.

Projetos futuros:

- `FlowOnRails.AspNetCore.Generators`: gerador incremental, separado do runtime.
- Testes do gerador: compilação de exemplos e diagnósticos.
- Testes de tradução/escrita: podem continuar no projeto de testes ASP.NET atual.

Não criar outro pacote de abstrações sem necessidade demonstrada. O gerador pode
analisar símbolos do runtime sem carregar sua assembly na execução do analisador.
Selecionar um target compatível com o host Roslyn e empacotar como analyzer.

O repositório ainda lista dependências Roslyn 4.8.0. Antes de escolhê-las para o
novo projeto, validar compatibilidade com o SDK .NET 10 e sintaxe C# usada aqui,
incluindo blocos `extension` e `field`. Não fixar versões neste plano sem essa prova.

## 14. Etapas pequenas e critérios de conclusão

| Etapa | Entrega | Evidência necessária |
|---|---|---|
| 0 | D02 aprovado; autor decide D04 e D05/D06 e fecha D01 | Exemplos das decisões e tabela de precedência aprovados |
| 1 | Descritores, herança por campo e índices de tradução | Testes determinísticos de global/controller/grupos/endpoint e omissão |
| 2 | Tradução explícita para ProblemDetails e fallback | Testes de instâncias, contratos ancestrais, ausência de mapa e exceções |
| 3 | Catálogo/SG básico de propriedades | Exemplos compilados, tipos referenciados/acessíveis e ausência de propriedades derivadas indevidas |
| 4 | Modo automático, ignore/rename e títulos convencionais | Testes de colisões, atributos, membros ocultos, getters não executados e siglas |
| 5 | Escrita ASP.NET e adaptadores de sucesso | Requisições reais em controllers/Minimal APIs, content type/status, customizações e cancelamento |
| 6 | Explicação de resolução e analisador de cobertura estática | Mensagens acionáveis; ausência de falsos avisos para genéricos intencionais |

Não chamar a fase do SG de concluída se só funcionar com tipos declarados no mesmo
arquivo/projeto do exemplo. Não chamar a escrita de concluída apenas por produzir
um objeto ProblemDetails sem verificar a resposta serializada.

## 15. Matriz mínima de cenários a transformar em testes

1. Erro visível, sem mapeamento: genérico.
2. Erro oculto, com mapeamento completo: genérico e nenhum getter executado.
3. Contrato concreto herdando descrição da família: propriedades concretas elegíveis.
4. Contrato ancestral selecionado: nenhuma propriedade adicional do descendente.
5. Primeiro candidato sem mapeamento e segundo válido: segundo escolhido.
6. Primeiro candidato com configuração inválida: diagnóstico, não fallback silencioso.
7. Endpoint muda só título: outros campos herdados segundo D02/D04.
8. Endpoint omite detalhe: detalhe global não reaparece.
9. Mesmo erro em controllers, grupos e aplicações diferentes: resultados isolados.
10. Configuração em ordem diferente: mesma tradução efetiva.
11. Projeção automática com propriedade ignorada cujo getter lança: getter não executado.
12. Rename colide com outra propriedade ou campo reservado: diagnóstico.
13. Projeção manual: automático não executado; descrição HTTP mantém a herança definida.
14. Conversor completo: substituição e validação conforme contrato escolhido.
15. Mesmo type URI herdado por irmãos: título coerente com a identidade.
16. Auto title com siglas/números/genéricos: resultados convencionados.
17. Tipos do domínio em assembly referenciada: catálogo gerado corretamente.
18. Tipo sem projetor, genérico aberto ou inacessível: comportamento explícito.
19. Null/default/atributos JSON e nomes de chaves: bytes finais testados.
20. Objeto aninhado com converter customizado: opções da aplicação respeitadas.
21. Getter/fábrica/conversor lança e requisição cancela: sem falsa falha de domínio.
22. Writer não aceita o formato: fallback HTTP definido e testado.
23. Explicação de resolução: não executa código do erro.
24. Configuração alterada após Build: planos existentes permanecem imutáveis.

## 16. Próxima conversa sugerida

Começar por três perguntas, sem tentar decidir a API inteira de uma vez:

1. **Respondida:** herdar por campo e distinguir herdar, definir e omitir.
2. Uma família compartilhará identidade/título por padrão, podendo optar por
   identidades próprias para os descendentes?
3. O catálogo do SG será declarado na camada HTTP e a configuração em execução
   escolherá usar o projetor automático ou manual?

Depois dessas decisões, revisar os exemplos do item 7 e escolher D01. Os demais
pontos podem ser fechados junto à etapa correspondente, antes de implementá-la.


## 17. Registro de decisões

- **D02 — aprovado em 2026-11-07:** configuração local herda os demais campos e
  permite omissão explícita. A aprovação não fecha automaticamente o tratamento
  de null retornado por fábricas, a combinação de projeção manual/automática nem
  a diferença entre convenção padrão e pedido explícito de convenção.
