# Proposta de uso no endpoint

> Implementação inicial concluída em 2026-11-08. Este arquivo preserva o planejamento;
> o contrato implementado e o exemplo executável estão no
> [guia de integração](../../src/FlowOnRails.AspNetCore/README.md).

Data: 2026-11-07; revisão em 2026-11-08. Planejamento, sem implementação ou commit.
Complementa [o plano de tradução](aspnetcore-translation.md) e
[a API de configuração](aspnetcore-translation-api.md).

## Experiência proposta

Manter o endpoint descrevendo apenas o sucesso:

```csharp
app.MapGet("/users/{id:guid}", async (
    Guid id,
    UserService service,
    CancellationToken cancellationToken) =>
{
    var result = await service.GetById(id, cancellationToken);

    return result.ToHttpResult(user => Results.Ok(user));
})
.WithName("GetUser");

app.MapPost("/users", async (
    CreateUserRequest request,
    UserService service,
    CancellationToken cancellationToken) =>
{
    var result = await service.Create(request, cancellationToken);

    return result.ToHttpResult(user => Results.CreatedAtRoute(
        routeName: "GetUser",
        routeValues: new { id = user.Id },
        value: user));
});
```

Os serviços, DTOs e extensões são ilustrativos. O GET precisa ter nome para que o
POST gere Location pela rota correspondente. Os selectors de URL/route values
recebem o valor de sucesso e não são executados no caminho de falha.

Controller no mesmo modelo:

```csharp
[HttpGet("{id:guid}")]
public async Task<ActionResult<UserDto>> Get(
    Guid id,
    CancellationToken cancellationToken)
{
    var result = await service.GetById(id, cancellationToken);

    return result.ToActionResult(user => Ok(user));
}
```

`service` representa um serviço injetado. Não alterar o estado da biblioteca base:
usar `TryUnwrap`/`Match` públicos; default Rail inválido continua lançando conforme
as regras existentes, sem se transformar em problema de domínio.

## Onde entra HttpContext

O autor aprovou as conversões gerais como base, evitando criar um helper para cada
retorno ASP.NET. Usar IResult no caminho HTTP e execução MVC nativa no outro.
A conversão pode decidir sucesso/falha
por `TryUnwrap` e reaproveitar resultados ASP.NET no sucesso. Para a falha, um
resultado próprio guarda o erro e adia a resolução até `ExecuteAsync(HttpContext)`.

1. O endpoint chama `ToHttpResult` ou `ToActionResult` com a fábrica de sucesso.
2. O ASP.NET executa o resultado com HttpContext ou ActionContext, conforme o caminho.
3. No sucesso, executar o resultado HTTP correspondente.
4. Na falha, obter o serviço de tradução por `httpContext.RequestServices`.
5. Consultar `ErrorPolicy.ResolveForRequest(error, httpContext)`, já implementado.
   Ele lê os metadados de endpoint, grupos e controller, conforme a precedência atual.
6. Selecionar o primeiro contrato candidato com mapa exato; sem candidato/mapa,
   produzir o problema genérico, conforme o plano existente.
7. Criar ProblemDetails novo, preencher o contrato escolhido e escrever a resposta.

O endpoint não precisa passar HttpContext, política ou catálogo. Não existe política
global estática; cada execução resolve os serviços da aplicação/requisição atual.
Não guardar HttpContext, serviços scoped ou instâncias de erro no cadastro singleton.

Falta de registro do serviço obrigatório é erro de configuração, não um caso de
ausência de mapa a esconder com fallback genérico. Definir a validação da integração
ao fechar o registro gerado e a composição dos serviços.

O contrato IResult recebe HttpContext no ExecuteAsync.
[IResult](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.http.iresult.executeasync?view=aspnetcore-10.0).
O MVC 10 reconhece IResult e o adapta para execução.
[Implementação MVC](https://github.com/dotnet/aspnetcore/blob/v10.0.0/src/Mvc/Mvc.Core/src/Infrastructure/ActionResultTypeMapper.cs).

## Conversões gerais como base

| Método | Retorno | Fábrica de sucesso |
|---|---|---|
| RailFor<T>.ToHttpResult | IResult | Func<T, IResult> |
| Rail.ToHttpResult | IResult | Func<IResult> |
| RailFor<T>.ToActionResult | ActionResult | Func<T, IActionResult> |
| Rail.ToActionResult | ActionResult | Func<IActionResult> |

O autor aprovou o retorno MVC como ActionResult e as fábricas com T para RailFor<T>
e sem argumento para Rail. No caminho MVC, retornar um ActionResult
próprio permite seu uso como IActionResult e a conversão padrão para ActionResult<T>;
não limitar a assinatura de retorno a IActionResult. Internamente o wrapper executa
o resultado MVC da fábrica, preservando seu caminho de execução.
[Conversão de ActionResult<T>](https://github.com/dotnet/aspnetcore/blob/v10.0.0/src/Mvc/Mvc.Core/src/ActionResultOfT.cs).

Fábricas síncronas, executadas somente no sucesso, uma vez na conversão; sem resultado
nulo. A falha é resolvida na execução HTTP/MVC com o contexto atual. Detalhes das
validações e exceptions de uso inválido serão definidos/testados no protótipo.

Wrappers Task/ValueTask e atalhos ToOk/ToNoContent/ToCreatedAtRoute ficam dispensados
da primeira entrega. O usuário pode usar await e os helpers nativos na fábrica.
Eles podem voltar como conveniência futura apenas se houver demanda.

Location deve ser gerado na execução do resultado, usando LinkGenerator/contexto.
O ASP.NET CreatedAtRoute já usa esse mecanismo e lança quando a rota não pode ser
gerada; não transformar esse problema de configuração em erro de domínio.
[CreatedAtRoute ASP.NET 10](https://github.com/dotnet/aspnetcore/blob/v10.0.0/src/Http/Http.Results/src/CreatedAtRouteOfT.cs).

## Escrita e limites da primeira proposta

Um IResult comum serve para ambos os modelos de endpoint. Controllers que esperem
IActionResult/ActionResult<T> exigiriam outra forma/adaptação; não alegar conversão
implícita entre esses contratos.

O ASP.NET também aceita valores T e ActionResult<T> em controllers. IResult é uma
escolha de execução, não a única interface pública de resposta possível. O autor
questionou a obrigação de usar IResult, portanto não considerar essa restrição aceita.

HttpResults não usam os formatters MVC. A proposta inicial segue o caminho JSON dos
resultados HTTP, alinhado à projeção em ProblemDetails. Não prometer negociação
XML/formatters MVC por retornar o mesmo IResult num controller.
[Retornos de controllers](https://learn.microsoft.com/en-us/aspnet/core/web-api/action-return-types?view=aspnetcore-10.0#httpresults-type).

Para falhas, avaliar integração com IProblemDetailsService e suas customizações.
Definir fallback quando nenhum writer aceitar o formato e testar customizações de
status/extensões da aplicação. Não prometer substituir resposta já iniciada.
Problema genérico: autor confirmou default 500 e pediu uma definição configurável.
Ele é usado quando a política exige genérico ou não há mapa de candidato autorizado.
Nome sugerido: GenericProblem, por representar uma definição HTTP; não é necessário
introduzir um Error artificial na biblioteca base.

## Adaptações gerais e outros retornos

Forma aprovada em princípio; assinaturas detalhadas propostas acima:

```csharp
// Caminho IResult, por exemplo numa Minimal API:
return result.ToHttpResult(value => Results.Ok(value));

// Caminho MVC, dentro de um controller:
return result.ToActionResult(value => Ok(value));
```

Ambos descrevem só o sucesso e compartilham a seleção de contratos e a montagem
de ProblemDetails na falha. O callback de sucesso é executado apenas no sucesso,
uma vez. O retorno MVC deve executar um IActionResult nativo, com ActionContext;
envelopar IResult e chamar ExecuteAsync não restaura os formatters MVC.

Essa base permite arquivos, texto, redirects e resultados próprios sem replicar
todos os helpers do ASP.NET:

```csharp
return result.ToHttpResult(file =>
    Results.File(file.Bytes, file.ContentType, file.Name));

return result.ToActionResult(file =>
    File(file.Bytes, file.ContentType, file.Name));
```

Os helpers nativos Created, Accepted/AcceptedAtRoute e CreatedAtAction podem ser
usados diretamente no callback. Respostas parciais/range podem ser delegadas aos resultados de
arquivo nativos; não são um simples status 206 a acrescentar ao tradutor.
Os 4xx/5xx de erros de domínio continuam vindo dos mapas.

No MVC, usar ObjectResult/OkObjectResult/CreatedAtRouteResult etc. deixa a seleção
do formatter ao MVC. Exemplo: com XML instalado e formato suportado pelo objeto,
Accept application/xml pode selecionar XML; Results.Ok não usa essa negociação.
As opções JSON de MVC e de HttpResults também são caminhos de configuração distintos.
[Formatação MVC](https://learn.microsoft.com/en-us/aspnet/core/web-api/advanced/formatting?view=aspnetcore-10.0),
[Resultados HTTP](https://learn.microsoft.com/en-us/aspnet/core/web-api/action-return-types?view=aspnetcore-10.0#httpresults-type).

Para ProblemDetails, a seleção/montagem é compartilhável; escolher e testar o writer
apropriado em cada adaptação. Não prometer suporte completo a qualquer formatter
para valores arbitrários em Extensions sem prova; nem impor uma escrita IResult
no caminho MVC e alegar que isso respeita suas opções.

Um tipo próprio com ambos os contratos também é uma alternativa técnica, mas
exigiria execuções realmente distintas e testes de seleção de caminho. Ainda não
foi escolhido; a proposta mais simples aqui é ter conversões explícitas por família.

## Configuração do problema genérico

Sugestão para manter junto dos demais mapas na classe de configuração:

```csharp
[GenericProblem(StatusCodes.Status500InternalServerError)]
private static void ConfigureGeneric(GenericProblemBuilder problem)
{
    problem.Type("https://example.com/problems/unexpected");
    problem.Title("Não foi possível concluir a operação");

    problem.Extensions((httpContext, extensions) =>
    {
        extensions["traceId"] = httpContext.TraceIdentifier;
    });
}
```

O autor confirmou GenericProblem configurável na mesma classe dos mapas, default
500. Nome e assinatura detalhada ainda provisórios. Sem esse método, usar 500 e texto neutro.
Com ele, permitir status/textos/identidade e dados genéricos próprios da aplicação.
Dados por ocorrência podem vir da requisição, como identificador de rastreamento;
não copiar propriedades do erro que a política não autorizou. Não exigir que o
usuário invente uma instância de erro do domínio para esse fallback.
No exemplo, ConfigureGeneric roda na construção da configuração e registra a
função de Extensions. Essa função só roda ao criar a resposta de uma requisição,
recebendo o contexto atual e o dicionário novo daquela ocorrência. Não capturar
HttpContext na configuração singleton nem armazená-lo depois de executar a função.
TraceIdentifier identifica a requisição para logs; manter esse valor na resposta
facilita a correlação, sem acessar o erro oculto.
[TraceIdentifier](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.http.httpcontext.traceidentifier?view=aspnetcore-10.0).
O autor pediu esclarecimento dessa fábrica; sua assinatura continua uma proposta.
Proposta: no máximo uma definição genérica efetiva por conjunto registrado na
aplicação; rejeitar duplicatas/conflitos, sem depender da ordem dos mapas.

## Contratos pequenos para consolidar no protótipo

- As quatro formas acima e o retorno MVC como ActionResult estão aprovados em
  princípio; validar no protótipo os comportamentos de execução e uso inválido.
- Fechar assinatura do GenericProblemBuilder; proposta: fábricas por ocorrência
  podem receber HttpContext para instance/traceId, sem receber o erro oculto.
- Validar integração entre writers HTTP/MVC, DI, duplicatas e callbacks inválidos.
  Falhas de getters/fábricas/cancelamento seguem o pipeline, sem conversão em erro
  de domínio ou fallback genérico silencioso.

Não há recurso novo solicitado para essa etapa. O próximo passo é uma prova pequena
com as duas formas de endpoint, em vez de ampliar novamente a API.

## Evidência necessária no protótipo

- Sucesso e falha reais em Minimal API e controller retornando IResult.
- Caminho IActionResult MVC respeita formatter/opções configurados; adaptar IResult
  por delegação não deve ser confundido com essa evidência.
- Escopos já existentes alteram a falha sem mudar a fábrica de sucesso do endpoint.
- Duas aplicações/provedores de serviço não compartilham política/catálogo.
- Sem mapas ou erro oculto: genérico e nenhum getter/projetor indevido executado.
- Fábrica de CreatedAtRoute produz 201 e Location correto; não roda na falha.
- Fábrica de NoContent não escreve corpo; default Rail continua inválido.
- Respeitar JSON/configuração de ProblemDetails e cancelamento da requisição.
- Genérico customizado versus default 500, sem executar getters do erro oculto.
- Callback geral permite arquivo/texto/resultados próprios e nunca roda na falha.

OpenAPI continua fora do recorte; o retorno IResult não promete metadados de erro.
