# Estabilização — leitura rápida

As quatro ondas do plano abrangem correções de crashes, precisão dos analisadores,
contratos de API, organização interna e preparação da validação de release.
A validação local de Release foi concluída: **1.537 testes em cada runtime**
(.NET 10 e .NET 11), **11 testes de scripts** e consumidores de pacotes nos dois
runtimes, incluindo async nativo no .NET 11. A solução compilou sem avisos ou erros.

| Assunto | Implementação e evidências |
| --- | --- |
| Crashes e metadados inconsistentes | Correções UBUG-01–03 e regressões descritas no [CHANGELOG](../../CHANGELOG.md#fixed) |
| LINQ, padrões, funções locais e endpoints HTTP | Correções UBUG-04/05/07–10 no [CHANGELOG](../../CHANGELOG.md#fixed) e [limites do analisador HTTP](../design/aspnetcore-mapping-analysis.md) |
| Igualdade de defaults e resultados anuláveis de Match | [Contratos públicos](2026-12-19-stabilization.md#contratos-públicos) e [semântica vigente](../operation-semantics.md) |
| Arquitetura, operadores, limites e consultas por corpo | [Estrutura das ferramentas](2026-12-19-stabilization.md#estrutura-das-ferramentas) |
| Motor único e compatibilidade entre pacotes | [Matriz de versões](2026-12-19-stabilization.md#distribuição) e [política de distribuição](../publishing.md#política-do-motor-de-análise) |
| Nulabilidade consistente entre SDKs 10 e 11 | [Restrições de ValueTask nos metadados](2026-12-21-release-validation.md#contratos-na-compilação-com-sdks-diferentes) |
| Testes HTTP, limpeza interna, estilo e documentação | [Consolidação da Onda 4](2026-12-21-release-validation.md#testes-http-e-validações-explícitas) |
| Validação completa e pendências de publicação | [Resultados de Release](2026-12-21-release-validation.md#validação-de-release) e [limites](2026-12-21-release-validation.md#limites-e-decisões-de-publicação) |

O [dossiê original](2026-11-30-dossie-unificado.md) preserva os achados e o catálogo
de ideias. A extração do analisador HTTP foi gradual; a coordenação da descoberta
continua em `Inspection`. Catálogos externos continuam limitados por `FORHTTP010`,
e callbacks nulos mantêm o contrato documentado. Novas operações e projetos não
fazem parte destas correções.

A revisão do diff, a definição das novas versões e a publicação continuam pendentes.
Os pacotes gerados são locais; não houve commit, envio ao remoto ou publicação.
