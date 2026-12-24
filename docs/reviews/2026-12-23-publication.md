# Publicação — 23/12/2026

## Estado da publicação

Atualizado em 24/12/2026 às 18:30 UTC (14:30 no fuso America/Porto_Velho).
Publicação concluída: as três releases estão públicas no GitHub e os três
pacotes podem ser baixados do NuGet. O CD do ASP.NET passou na segunda tentativa,
incluindo a verificação contra a dependência pública FlowOnRails 0.5.0.

| Pacote | Release pública | CD | NuGet |
| --- | --- | --- | --- |
| FlowOnRails 0.5.0 | [v0.5.0](https://github.com/Alguem5381/FlowOnRails/releases/tag/v0.5.0) | [Aprovado](https://github.com/Alguem5381/FlowOnRails/actions/runs/51488973278) | [Disponível](https://www.nuget.org/packages/FlowOnRails/0.5.0) |
| FlowOnRails.Analysis 0.5.0 | [analysis/v0.5.0](https://github.com/Alguem5381/FlowOnRails/releases/tag/analysis/v0.5.0) | [Aprovado](https://github.com/Alguem5381/FlowOnRails/actions/runs/51489315654) | [Disponível](https://www.nuget.org/packages/FlowOnRails.Analysis/0.5.0) |
| FlowOnRails.AspNetCore 0.3.0 | [aspnetcore/v0.3.0](https://github.com/Alguem5381/FlowOnRails/releases/tag/aspnetcore/v0.3.0) | [Aprovado na tentativa 2](https://github.com/Alguem5381/FlowOnRails/actions/runs/51490483594/attempts/2) | [Disponível](https://www.nuget.org/packages/FlowOnRails.AspNetCore/0.3.0) |

O CD confirmou o aceite do envio da base em `2026-12-24T02:13:40Z`, do Analysis
em `2026-12-24T02:16:21Z` e do ASP.NET em `2026-12-24T18:26:08Z`. O aceite do
envio não confirma disponibilidade para instalação. Às 18:21 UTC, os pacotes
base e Analysis foram baixados do feed público: seus hashes foram registrados,
e a DLL Analysis é idêntica entre a base e a API separada.

Às 18:30 UTC, o pacote ASP.NET também foi baixado do feed público e o conjunto
dos três pacotes passou pela inspeção de conteúdo. As evidências estruturadas,
incluindo os hashes dos arquivos públicos, estão em
[publication.json](2026-12-23-release-evidence/publication.json).

No primeiro CD do ASP.NET, build, testes .NET 10/11, empacotamento, consumidores
isolados e consumidores `runtime-async` passaram. A etapa `--published-base`
falhou com `NU1102`: o feed público ainda oferecia no máximo FlowOnRails 0.4.0.
O bloqueio impediu o envio de uma integração cuja dependência ainda não podia
ser restaurada. Com a base pública disponível, a segunda tentativa passou por
todas as etapas, incluindo consumidores .NET 10/11 contra essa dependência,
autenticação Trusted Publishing e envio ao NuGet. Não foi necessário alterar
o código, mover tags ou desabilitar a verificação.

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

## Verificação dos pacotes públicos

O verificador de estrutura aprovou os três arquivos baixados do NuGet, incluindo
as DLLs esperadas, documentação XML, README, licença e dependências. As versões
conferidas são base 0.5.0, Analysis 0.5.0 e ASP.NET 0.3.0. Todos os manifestos
identificam o commit de origem `bd805650db69ab81c3dc44cd30e9e5878cef539c`.

O satélite declara FlowOnRails 0.5.0 como dependência mínima e não embute outra
DLL Analysis. A base e a API separada contêm exatamente a mesma DLL Analysis.
Não restam etapas pendentes de publicação deste conjunto de versões.
