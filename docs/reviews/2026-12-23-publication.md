# Publicação — 23/12/2026

## Estado da publicação

Atualizado em 24/12/2026 às 02:43 UTC (23/12 no fuso America/Porto_Velho).
As três releases estão públicas no GitHub. Os envios da base e da API Analysis
foram aceitos pelo NuGet, mas ainda aguardam validação e indexação. A publicação
do ASP.NET permanece pendente da disponibilidade pública da base 0.5.0.

| Pacote | Release pública | CD | NuGet |
| --- | --- | --- | --- |
| FlowOnRails 0.5.0 | [v0.5.0](https://github.com/Alguem5381/FlowOnRails/releases/tag/v0.5.0) | [Aprovado](https://github.com/Alguem5381/FlowOnRails/actions/runs/51488973278) | Envio aceito; validando |
| FlowOnRails.Analysis 0.5.0 | [analysis/v0.5.0](https://github.com/Alguem5381/FlowOnRails/releases/tag/analysis/v0.5.0) | [Aprovado](https://github.com/Alguem5381/FlowOnRails/actions/runs/51489315654) | Envio aceito; aguardando validação e indexação |
| FlowOnRails.AspNetCore 0.3.0 | [aspnetcore/v0.3.0](https://github.com/Alguem5381/FlowOnRails/releases/tag/aspnetcore/v0.3.0) | [Interrompido na dependência pública](https://github.com/Alguem5381/FlowOnRails/actions/runs/51490483594) | Ainda não enviado |

O CD confirmou o aceite do envio da base em `2026-12-24T02:13:40Z` e do Analysis
em `2026-12-24T02:16:21Z`. Esse aceite não confirma disponibilidade para instalação.
O painel autenticado do NuGet mostrou a base como `Validating` e o Analysis com
validação/indexação pendentes. Os manifestos públicos das duas versões ainda
retornavam HTTP 404 na checagem registrada acima.

A atualização do painel da base às 02:43 UTC confirmou `Validating`, cerca de
30 minutos após o envio. O NuGet informa nessa página que validação e indexação
podem levar até uma hora. Não foi informada rejeição do pacote. As evidências
estruturadas estão em [publication.json](2026-12-23-release-evidence/publication.json).

No primeiro CD do ASP.NET, build, testes .NET 10/11, empacotamento, consumidores
isolados e consumidores `runtime-async` passaram. A etapa `--published-base`
falhou com `NU1102`: o feed público ainda oferecia no máximo FlowOnRails 0.4.0.
O bloqueio impediu o envio de uma integração cuja dependência ainda não podia
ser restaurada. A próxima etapa é repetir esse job quando a base 0.5.0 estiver
disponível; a verificação da dependência deve permanecer habilitada.

## Origem e verificações

As três tags apontam para
[`bd805650db69ab81c3dc44cd30e9e5878cef539c`](https://github.com/Alguem5381/FlowOnRails/commit/bd805650db69ab81c3dc44cd30e9e5878cef539c).
O código foi integrado na `main`; o commit posterior
[`571a20e`](https://github.com/Alguem5381/FlowOnRails/commit/571a20efc0fbe917588397329e80447f062dc873)
ajusta somente links das notas para sua apresentação fora do repositório.
As tags não foram movidas. A branch `release/0.5.0` foi preservada.

O [CI da preparação](https://github.com/Alguem5381/FlowOnRails/actions/runs/51485568023),
o [CI da integração](https://github.com/Alguem5381/FlowOnRails/actions/runs/51486760432)
e o [CI dos links](https://github.com/Alguem5381/FlowOnRails/actions/runs/51488621950)
passaram. Os corpos das três releases foram comparados com as
[notas da atualização](../releases/0.5.0.md) e coincidem após normalização de
quebras de linha e espaços nas extremidades.

A [preparação da release](2026-12-23-release-readiness.md) registra a matriz local:
1.625 testes em cada SDK, 3.250 execuções aprovadas no total, além dos testes
de seleção/estrutura dos pacotes e dos consumidores isolados. Os limites
documentados continuam aplicáveis; aprovação dos testes não certifica ausência
de outros defeitos.

## Confirmação ainda pendente

Para encerrar a publicação, falta confirmar a disponibilidade dos três pacotes
no NuGet, concluir o CD do ASP.NET contra a base pública e inspecionar os
artefatos baixados do feed. Essa inspeção deve verificar versões, dependência
mínima do satélite, composição dos pacotes e identidade da DLL Analysis entre
o pacote base e a API separada.
