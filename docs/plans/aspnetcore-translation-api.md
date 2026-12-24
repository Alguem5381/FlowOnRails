# Rascunho da API de tradução HTTP

> Implementação inicial concluída em 2026-11-08. Este arquivo preserva o planejamento;
> o contrato implementado e o exemplo executável estão no
> [guia de integração](../../src/FlowOnRails.AspNetCore/README.md).

Data: 2026-11-07. Proposta para revisão, sem implementação ou commit.
Complementa [o plano ativo](aspnetcore-translation.md). O autor considerou o formato
adequado em princípio. Assinaturas, diagnósticos e nomes exatos abaixo ainda são
propostas; os tipos e o registro continuam hipotéticos.

## Motivação da revisão

O autor considerou desagradável separar atributos de assembly da configuração
fluente de cada erro. Atributos de assembly podem estar no mesmo arquivo, mas não
associam visualmente os metadados ao corpo da configuração correspondente.

Proposta: métodos de configuração agrupados numa classe parcial da camada HTTP.
Atributos dos métodos fornecem status e modo/formato da projeção. O corpo do método
mantém as fábricas tipadas e os callbacks manuais no mesmo lugar.

A configuração de tradução continua separada de `AddFlowOnRailsVisibility`.
Nenhum registro de tradução modifica regras de visibilidade ou adiciona HTTP ao domínio.

## Exemplo de uso proposto

```csharp
[ErrorAssembly(typeof(DomainError))]
[ErrorAssembly(typeof(BillingError))]
public static partial class ApiProblems
{
    [HttpProblem(StatusCodes.Status404NotFound)]
    [AutomaticExtensions]
    [UseDataField]
    private static void ConfigureUserNotFound(
        ProblemBuilder<UserNotFound> problem)
    {
        problem.Type("https://example.com/problems/user-not-found");
        problem.Title("Usuário não encontrado");
        problem.Detail(error => $"O usuário {error.UserId} não foi encontrado.");
    }

    [HttpProblem(StatusCodes.Status422UnprocessableEntity)]
    private static void ConfigureInvalidOrder(
        ProblemBuilder<InvalidOrder> problem)
    {
        problem.Type("https://example.com/problems/invalid-order");
        problem.Title("Pedido inválido");

        problem.Extensions((error, extensions) =>
        {
            extensions["orderId"] = error.OrderId;
            extensions["reason"] = error.Reason;
        });
    }
}
```

`UserId`, `OrderId` e `Reason` são propriedades hipotéticas dos erros do exemplo.
`DomainError` serve como referência à assembly do domínio, não como raiz de
herança da configuração. O tipo de erro do método vem de `ProblemBuilder<TError>`;
assim, não é necessário repetir o mesmo tipo no atributo.

O SG pode registrar os métodos dessa classe por um ponto de entrada gerado:

```csharp
builder.Services.AddApiProblems();
```

Esse nome ilustra uma possibilidade; confirmar o contrato do registro num protótipo.
A classe estática não pode ser usada como argumento genérico de um registro
`AddFlowOnRailsTranslation<ApiProblems>()`. Um método gerado evita esse problema.
A associação deve ser explícita, sem varredura por reflexão ou estado global estático.

## Contrato dos métodos e chamada gerada

O nome `ConfigureUserNotFound` é livre; não é uma convenção que precise ser
reproduzida. `[HttpProblem]` identifica a configuração, e o argumento genérico
de `ProblemBuilder<TError>` identifica seu erro. Renomear o método não muda o mapa.

Proposta de assinatura mínima aceita:

- Método ordinário `static void`, com corpo, síncrono e sem parâmetros genéricos.
- Exatamente um parâmetro por valor do tipo `ProblemBuilder<TError>`.
- `TError` fechado, derivado de `Error` e acessível ao código gerado.
- Classe de configuração `static partial`; começar com classes de nível superior
  não genéricas, para manter simples o contrato inicial do ponto de entrada gerado.
- `private` é permitido; não exigir tornar o configurador público.

O SG emite outra parte de `ApiProblems`. Essa parte chama diretamente os métodos
encontrados, por exemplo `ConfigureUserNotFound(builderDoErro)`, e pode acessar os
membros privados por integrar o mesmo tipo parcial.
[Tipos parciais em C#](https://learn.microsoft.com/en-us/dotnet/csharp/programming-guide/classes-and-structs/partial-classes-and-methods).

Fluxo: chamada explícita a `AddApiProblems()` -> registro gerado -> criação dos
builders de cada erro e chamadas aos métodos -> validação e snapshot imutável em DI.
O corpo dos configuradores roda na construção do cadastro, uma vez por registro,
não a cada requisição. Fábricas registradas, como o delegate de `Detail`, rodam
posteriormente para cada ocorrência traduzida.

Sem `[HttpProblem]`, um método é comum/helper e não é registrado automaticamente.
Não tentar adivinhar que ele seria uma configuração esquecida apenas pelo nome ou
pela presença de um parâmetro builder. Markers isolados, como `[AutomaticExtensions]`
sem `[HttpProblem]`, são intenção explícita suficiente para diagnosticar uso inválido.

Gerar o registro não o executa automaticamente. O consumidor precisa chamar
`AddApiProblems()`. O gerador não garante estaticamente que esse registro será
executado em todo caminho de inicialização; dependências ausentes ficam sob a
validação da integração/DI, sem fingir uma garantia de compilação sobre todo startup.

## Atributos sem booleanos

Preferência sugerida pelo autor, incorporada ao rascunho:

- `[HttpProblem(status)]`: método, uma ocorrência, status obrigatório.
- `[AutomaticExtensions]`: método, uma ocorrência; ausência significa sem automação.
- `[UseDataField]`: método, uma ocorrência; requer `[AutomaticExtensions]` nesta versão.
- `[ErrorAssembly(typeof(Marker))]`: classe, múltiplas ocorrências permitidas,
  conforme confirmado pelo autor; deduplicar assemblies referidas por vários markers.

`AttributeUsage` limita alvo e repetição, sem herança implícita. A assinatura do
método e a combinação de atributos exigem validação nossa; `AttributeUsage` sozinho
não impõe esses contratos. Atributos reconhecidos usados no alvo incorreto e
argumentos incompatíveis já podem ser rejeitados pelo compilador C#.

## Divisão de responsabilidades

- Atributos do método: status obrigatório, automático versus não automático,
  formato direto versus data; todos disponíveis estaticamente ao SG.
- Corpo: identidade type, título, detalhe/instance e extensões manuais.
- Classe: conjunto de mapas e assemblies de domínio escolhidos para descoberta.
- Integração HTTP: consulta a visibilidade e encontra o cadastro exato do candidato.

Atributos podem ser aplicados a métodos e classes; o gerador lê os dados simbólicos,
sem executar construtores de atributos ou callbacks de configuração durante a geração.
[Especificação C#](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/attributes).

Não oferecer no builder outro método que redefina status ou modo/formato, evitando
duas fontes e mantendo verdadeiros os diagnósticos estáticos. Os corpos podem usar
condições e helpers para os campos restantes; não precisamos interpretá-los no SG.

O método de configuração roda na construção do cadastro. Delegates que ele registra
para valores por ocorrência rodam na tradução da instância durante a requisição.
Ainda definir o contexto necessário para `Instance`, sem introduzir I/O implicitamente.

## Descoberta proposta

1. Encontrar os métodos com `HttpProblemAttribute` e suas classes de configuração
   no projeto da API. Esse ponto de entrada é explícito para o pipeline do SG.
2. Considerar automaticamente a assembly do projeto atual. Acrescentar cada assembly
   indicada por `ErrorAssembly(typeof(UmTipoDaAssembly))` na classe de configuração.
3. Percorrer os tipos declarados nessas assemblies, incluindo tipos aninhados,
   verificando a cadeia de bases para identificar descendentes de `Error`.
4. Distinguir contratos fechados/acessíveis de genéricos abertos ou inacessíveis ao
   código gerado. Incluir ancestrais abstratos quando forem contratos projetáveis.
5. Associar mapas aos tipos fechados exatos declarados nos parâmetros dos métodos.
   A declaração de um contrato genérico fechado também informa esse fechamento
   ao gerador; não enumerar todos os fechamentos possíveis de uma definição aberta.
6. Gerar projetores necessários aos mapas automáticos, registros tipados e metadados
   de diagnóstico. Descobrir erros adicionais não obriga gerar código inútil para eles.

Descoberta não concede visibilidade e não infere status, tradução nem retornos de
endpoints. Um erro descoberto sem mapa só pode usar outro candidato já autorizado
pela política existente; caso contrário, genérico. Um diagnóstico de cobertura de
todos os erros descobertos continua adiado, conforme o recorte atual.

Não seguir referências transitivas automaticamente nem carregar assemblies em
execução para procurar tipos. Os dados vêm dos símbolos/referências da compilação.
O marker seleciona uma assembly, sem exigir marcação em cada record do domínio.
As declarações podem ser repetidas para outros domínios, sem mudar os mapas existentes.

A documentação recomenda entrada por atributo com `ForAttributeWithMetadataName`.
Isso ajuda a achar a configuração; o custo de procurar derivados nos assemblies
selecionados ainda existe. Extrair modelos pequenos/equivalentes e validar o reuso
incremental e cancelamento no protótipo.
[Guia Roslyn](https://github.com/dotnet/roslyn/blob/main/docs/features/incremental-generators.cookbook.md#use-forattributewithmetadataname).

## Diagnósticos e formato

Critério proposto: erro quando não é possível montar com segurança o cadastro
declarado; warning quando há um comportamento válido e definido que ainda pode
surpreender, como a omissão de uma propriedade reservada no automático direto.

| Situação | Diagnóstico proposto |
|---|---|
| Método marcado não estático, async, genérico, sem corpo ou com retorno diferente de void | Erro no método |
| Número/tipo/modificador de parâmetros incompatível | Erro no método/parâmetro |
| Classe incompatível com o contrato static partial definido acima | Erro na classe |
| Tipo de erro inválido/aberto/inacessível | Erro; evitar duplicar diagnóstico que o C# já emitiu por constraint |
| Mais de um mapa do mesmo contrato no mesmo conjunto | Erro nos mapas conflitantes |
| UseDataField sem AutomaticExtensions, ou marker de projeção sem HttpProblem | Erro no atributo |
| Status incompatível com a política de valores aceita pela biblioteca | Erro no argumento; faixa exata a definir na implementação |
| Propriedade automática direta conflita com membro básico | Warning e omissão da atribuição |
| Erro descoberto sem mapa | Genérico/candidato autorizado; analisador de cobertura continua adiado |

O diagnóstico deve apontar a declaração do usuário e explicar a assinatura/correção
esperada, evitando depender de mensagens incidentais no arquivo gerado. Um
generator/analyzer pode reportar diagnósticos à compilação; avisos podem ser
promovidos a erro pela configuração do projeto.
[Roslyn ReportDiagnostic](https://learn.microsoft.com/en-us/dotnet/api/microsoft.codeanalysis.sourceproductioncontext.reportdiagnostic).

Com modo/formato estáticos, o SG sabe quando uma projeção automática direta terá
colisões com type/title/status/detail/instance: emitir warning e não gerar a
atribuição conflitante. Em `data`, os nomes ficam dentro do objeto agrupador.
No manual, a escolha das chaves é da aplicação.

Validar assinatura dos métodos e cadastros duplicados por tipo fechado. Configurações
inválidas feitas no corpo, como projeção manual num mapa declarado automático,
podem continuar exigindo validação ao construir o cadastro; não prometer análise
completa de todos os caminhos dos métodos.

Propostas de comportamento ainda a validar no exemplo: automático/manual exclusivos;
sem automático e sem callback manual, não copiar propriedades. Rejeitar duplicatas
sem depender da ordem de descoberta, conforme a tabela acima.

## Null e opção futura

Manter null está confirmado. O SG poderia gerar testes de null em execução, mas
não implementaremos omissão condicional nesta etapa. O autor sugeriu uma opção
futura como `HideEmptyData`; necessidade e semântica de "empty" ficam adiadas
(null, string vazia, coleção vazia e objeto data sem membros são casos diferentes).

## Limite da geração de implementação

O ponto de entrada público gerado precisa estar disponível para a análise da IDE.
Projetores internos podem usar `RegisterImplementationSourceOutput` quando isso
respeitar o contrato de ausência de impacto semântico no código consumidor.
Não marcar todo o catálogo como dispensável se o código escrito depende de seus
símbolos. Confirmar essa divisão no protótipo, sem contornar o agendamento do host.

## Próximo passo de validação

Revisar essa experiência de uso com o autor antes de criar classes/atributos no
runtime. Depois, um exemplo compilável deve provar: descoberta de assembly
referenciada, mapa exato/ancestral, chamada dos métodos privados via classe parcial,
warning apenas no automático direto, data e registro explícito por DI.
