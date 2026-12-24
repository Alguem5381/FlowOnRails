# Estabilização: contratos, ferramentas e pacotes

A [consolidação de Release de 21/12/2026](2026-12-21-release-validation.md)
registra as verificações posteriores a este recorte.

## Contratos públicos

- `RailFor<T>.Match` e os quatro `MatchAsync` aceitam resultados anuláveis.
  As formas de chamada por instância e estática são verificadas com warnings
  tratados como erros. As operações que constroem valores de sucesso mantêm
  a restrição `notnull`.
- `MatchAsync` aguarda a origem, mas preserva como valor um awaitable retornado
  pelo callback genérico. Observers assíncronos de `TapAsync`/`TapErrorAsync`
  continuam sendo aguardados, inclusive quando retornam Task/ValueTask sem valor.
- `Equals`, `GetHashCode`, `==` e `!=` aceitam defaults. Um default é igual apenas
  a outro default do mesmo tipo construído e difere de qualquer Rail válido.
  Observação, extração, conversão e composição continuam rejeitando defaults.
- Callbacks não são validados antecipadamente: apenas o ramo ativo os invoca.
  `Discover` registra tipos sem instalar tradução, conceder visibilidade ou
  disponibilizar um registro consultável.

Os contratos estão em [semântica das operações](../operation-semantics.md) e na
[matriz assíncrona](../async-operations.md). As baselines versionadas são
[base](../../src/FlowOnRails/PublicAPI.txt),
[API de análise](../../src/FlowOnRails.Analysis/PublicAPI.txt) e
[ASP.NET](../../src/FlowOnRails.AspNetCore/PublicAPI.txt).

## Estrutura das ferramentas

O [leitor semântico HTTP](../../src/FlowOnRails.AspNetCore.Generators/EndpointMappingAnalyzer.Semantics.cs)
centraliza a associação de argumentos e receivers. O
[resolvedor de visibilidade](../../src/FlowOnRails.AspNetCore.Generators/EndpointPolicyResolver.cs)
recebe snapshots imutáveis dos escopos, sem percorrer sintaxe nem emitir
diagnósticos. A precedência de regras não depende dos valores numéricos do enum.
Há 36 cenários diferenciais comparando cobertura estática com visibilidade e
tradução em execução.

A descoberta de aplicações e rotas e sua configuração são coordenadas por
`Inspection`. O runtime usa seu próprio modelo indexado, e o analisador HTTP
continua sendo registrado por compilação.

O motor possui um [catálogo explícito de operadores](../../src/FlowOnRails.Analysis/Internal/RailOperators.cs),
protegido por uma conferência de completude contra a API pública. Os
[limites nomeados](../../src/FlowOnRails.Analysis/Internal/AnalysisLimits.cs)
preservam os valores existentes. Consultas de vários switches no mesmo corpo
compartilham uma interpretação; funções locais e lambdas têm entradas próprias.
A inspeção HTTP propaga cancelamento, indexa registros MVC uma vez e interrompe
ciclos de aliases de rotas sem tratá-los como escopos conhecidos.

## Distribuição

Somente o pacote base instala `FlowOnRails.Analysis.dll` como analyzer. O pacote
ASP.NET usa essa cópia transitiva. A API independente continua disponível como
biblioteca para ferramentas Roslyn. A
[política de compatibilidade](../publishing.md#política-do-motor-de-análise)
define o proprietário do motor e a verificação de versões cruzadas.

O verificador aceita `--base-package`, que troca somente a base em um feed
temporário e preserva o binário HTTP. Os consumidores usam NuGet e caches novos,
sem referências aos projetos da biblioteca.

| Base usada com o mesmo pacote HTTP | Resultado |
| --- | --- |
| `0.4.0`, build atual | HTTP/MVC, geração, diagnósticos e resumos aprovados |
| `0.4.0`, artefato anterior em `artifacts/release-0.4.0/packages` | Mesmos checks aprovados |
| `0.4.1`, variante local do build atual | Mesmos checks aprovados com a versão de assembly `0.4.1.0` |
| `0.3.0`, artefato de `artifacts/release-0.3.0` | Restauração rejeitada com `NU1605`, por exigir base `>= 0.4.0` |

Cada combinação aceita confirmou um único motor nos assets restaurados, pertencente
à base. A variante `0.4.1` foi produzida apenas para testar o carregamento com outra
versão; ela não representa uma release publicada nem certifica código futuro.
Os dois builds `0.4.0` possuem a mesma versão nominal e conteúdos diferentes.

## Validação

SDK 10.0.116, testes em .NET 10 e configuração Debug:

| Recorte | Casos aprovados |
| --- | ---: |
| API pública do runtime | 709 |
| Runtime e igualdade | 93 |
| Analisadores e API Roslyn | 435 |
| Ferramentas HTTP, baselines e paridade de visibilidade | 177 |
| Traduções HTTP, incluindo `Discover` | 15 |
| **Total .NET** | **1.429** |
| Scripts de pacotes e seleção de releases | 11 |

Os consumidores isolados compilam em Release, a partir de pacotes locais Debug.
A execução final do conjunto atual aprovou os consumidores da base, ASP.NET,
analisadores e API pública de análise. Os builds positivos terminaram sem warnings
ou erros; os cenários negativos de geração e cobertura produziram os diagnósticos
esperados, sem falhas de carregamento das ferramentas.
A validação completa da solução em Release, o .NET 11, a experiência no IDE e a
restauração contra o NuGet público permanecem fora deste recorte. A matriz de
pacotes e as instruções de reprodução estão no
[guia dos consumidores](../../tests/packaging/README.md).
