# Preparação da release — 23/12/2026

Este documento registra a preparação local. O estado efetivo das releases e dos
envios ao NuGet está no [relatório de publicação](2026-12-23-publication.md).

## Versões e migração

A branch `release/0.5.0` parte da `main` publicada
(`8d694708b76162d830c0d38f1ef8f037796f82c2`) e preserva as correções da
[estabilização](2026-12-21-release-validation.md) e das
[revisões independentes](2026-12-22-correcoes-revisoes.md).

| Pacote | Versão preparada | Tag proposta | Dependência mínima |
| --- | --- | --- | --- |
| FlowOnRails | 0.5.0 | `v0.5.0` | .NET 10 |
| FlowOnRails.Analysis | 0.5.0 | `analysis/v0.5.0` | Roslyn 5.0.0 |
| FlowOnRails.AspNetCore | 0.3.0 | `aspnetcore/v0.3.0` | FlowOnRails 0.5.0 |

As versões anteriores já existem no
[GitHub](https://github.com/Alguem5381/FlowOnRails/releases) e no NuGet
([base](https://www.nuget.org/packages/FlowOnRails/0.4.0),
[ASP.NET Core](https://www.nuget.org/packages/FlowOnRails.AspNetCore/0.2.0)).
Os índices públicos consultados não continham as novas versões; o identificador
separado Analysis ainda não tinha publicação.

As [notas da atualização](../releases/0.5.0.md) e o
[CHANGELOG](../../CHANGELOG.md) explicam igualdade em defaults, resultados
nullable de Match, restrições de ValueTask e atualização conjunta de base/satélite.
Entradas antigas já presentes na tag 0.4.0 não são apresentadas como funcionalidades
novas desta estabilização. Guias e instruções de instalação usam as versões novas;
as evidências históricas conservam as versões dos artefatos que realmente testaram.

O conjunto suportado desta linha é base 0.5.0 com satélite 0.3.0. O satélite
anterior embute outro motor; sua mistura com a base nova não é declarada validada.
O `.nuspec` do pacote novo exige base 0.5.0 e o verificador confere a presença
de um único motor na aplicação. A API Analysis permanece um pacote de ferramentas.

## Validação completa

Configuração Release, SDKs 10.0.100 e 11.0.100, sem mudar os frameworks publicados.
O build completo da solução no SDK 10 passou sem avisos ou erros.

| Componente | .NET 10 | .NET 11 |
| --- | ---: | ---: |
| Analisadores e API Roslyn | 527 | 527 |
| Geradores HTTP e baselines | 185 | 185 |
| Runtime ASP.NET e integração HTTP | 111 | 111 |
| API pública do runtime | 709 | 709 |
| Runtime e igualdade | 93 | 93 |
| **Total** | **1.625** | **1.625** |

São 3.250 execuções .NET aprovadas, sem falhas ou testes ignorados, além dos
11 testes dos scripts de pacotes/seleção de releases. As três tags propostas
selecionam exatamente seus projetos, versões e arquivos `.nupkg`.

Os resultados dos consumidores isolados e os hashes dos pacotes são registrados
em [release-evidence/validation.json](2026-12-23-release-evidence/validation.json).
Os três pacotes foram produzidos pelo SDK 10; as consultas C# 15 usam o host do SDK 11.
Os comandos correspondentes estão no [guia de publicação](../publishing.md).

Os consumidores passaram em .NET 10 e .NET 11, e novamente no 11 com
`runtime-async=on`: respostas HTTP/MVC, diagnósticos, ativação/desativação,
metadados entre assemblies e 12 consultas C# 15 com Roslyn 5.12.0.
Após essas execuções, o pacote base foi reempacotado somente para corrigir o
título de migração e incluir o link das notas no README. Além do README, o NuGet
regenerou metadados de relacionamentos e propriedades do pacote. A comparação
confirmou que todos os binários são idênticos; a estrutura dos três pacotes foi
conferida novamente. Os hashes anteriores e posteriores estão preservados na evidência.

O acesso Git por SSH foi conferido sem modificar o remoto. Os itens de documentação
da solução, links locais e imagens dos relatórios são conferidos para publicação.

## Limites e sequência de publicação

Os testes não certificam ausência de outros defeitos. Permanecem os limites
documentados do motor, a invalidação global do gerador e a configuração
`fullSolution` para cobertura HTTP durante a edição no VS Code.

Esta é uma validação local de preparação, anterior aos commits da release.
Os pacotes locais identificam o conteúdo testado; o CD reconstruirá os artefatos
a partir das tags definitivas. Não houve commit, integração, envio, criação de tags
ou publicação nesta etapa.

A sequência restante é registrar as alterações em commits coerentes, obter CI
aprovado, integrar na `main` e publicar as releases com suas tags novas. A base
precisa estar disponível no NuGet antes do satélite. Analysis tem release própria.
O CD do satélite ainda executará `--published-base` contra a base pública nova;
essa combinação não pode ser testada no feed público antes de a base ser publicada.
Autenticação Trusted Publishing e envio real também são confirmados pelo CD,
não pelos testes locais.
