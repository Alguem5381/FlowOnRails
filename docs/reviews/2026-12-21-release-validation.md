# Consolidação da estabilização — 21/12/2026

## Escopo

Este documento acompanha a implementação das quatro ondas do
[dossiê unificado](2026-11-30-dossie-unificado.md#6-plano-conjunto-consensuado-para-a-atualização-antigravity--codex).
O [resumo de estabilização](2026-12-21-stabilization-summary.md) oferece uma leitura
rápida. Os contratos, a decomposição do analisador HTTP e a matriz de versões da
Onda 3 estão no [relatório de contratos e pacotes](2026-12-19-stabilization.md).

## Testes HTTP e validações explícitas

`ResultIntegrationTests` e `GeneratedCatalogTests` usam TestServer. As requisições
continuam atravessando roteamento, Minimal APIs, MVC, formatadores e tradução de
problemas, usando um handler em memória que dispensa portas locais e proxies.
A dependência TestHost 10.0.0 fica somente no projeto de testes; os pacotes de
produção não a recebem.

O consumidor isolado de pacotes mantém Kestrel para verificar a aplicação
empacotada. Seu cliente de loopback desabilita proxies explicitamente. Esse
recorte ainda precisa de permissão para abrir uma porta local.

`Bind` e `RecoverWith` nomeiam a validação dos resultados de callbacks como
`EnsureInitialized`, preservando as exceções para defaults. A conversão que
descarta o valor em `Rail.Check<TChecked>` é explícita. O isolamento de limitações
de chamadas pertence a um escopo descartável de `AnalysisSession`: explicações
locais são restauradas e incorporadas ao resumo mesmo em saídas excepcionais.

A resolução de getters removeu os ramos de declaração de propriedade/indexador.
Os símbolos de getters com corpo de expressão fornecem `ArrowExpressionClauseSyntax`;
essa expressão e seus ancestrais já levam ao CFG. Dois casos verificam a resolução
e o erro retornado após a remoção. Outros seis casos comparam chamadas posicionais
ou nomeadas em métodos, funções locais e lambdas, cada um em três fronteiras:
fonte local, PE de referência e `CompilationReference`.

## Contratos na compilação com SDKs diferentes

A comparação de API encontrou metadados diferentes entre os SDKs 10 e 11 para
`ValueTaskExtensions.MapAsync`. A inspeção das assinaturas também identificou
restrições `notnull` declaradas no fonte e ausentes em seis forwarders de
ValueTask. As sobrecargas afetadas de `CheckAsync`, `BindAsync` e `MapAsync` foram
movidas de blocos de extensão para métodos de extensão convencionais, preservando
os corpos, as formas de chamada e a rejeição de valores nulos em execução.

A baseline passa a exigir essas restrições explicitamente. Quatro casos adicionais
conferem os parâmetros genéricos dos métodos assíncronos de todas as famílias.
`MatchAsync` continua aceitando resultados anuláveis, como definido no contrato.
Chamadas estáticas que antes escapavam da restrição podem passar a produzir
avisos de nulabilidade; o runtime já rejeitava valores de sucesso nulos.

## Configuração e documentação

- `Directory.Build.props` centraliza warnings como erros; os testes importam essa
  configuração antes de definir seu framework. Propriedades redundantes foram
  removidas dos projetos correspondentes.
- `.editorconfig` sugere `var`, permite omitir chaves em instruções simples e
  evita preservar instruções de controle na mesma linha. Não houve reformatação
  geral do repositório.
- CI inclui pushes e PRs de `release/*`, além de `main` e `develop`.
- Os históricos de diagnósticos usam as tags existentes: FORFLOW001–003 em 0.3.0;
  FORHTTP001–008 em 0.1.0; FORHTTP009–010 em 0.2.0. Os descritores HTTP usam IDs
  completos, permitindo que o verificador Roslyn confira seu histórico.
- A [especificação interna](../design/analysis-domain-and-summaries.md) documenta
  ordem semântica, limites da representação, junções, dependências de parâmetros
  e schemas 1–3. Ela distingue as operações implementadas de uma prova formal de
  propriedades de látice.
- Guias atuais usam as versões do checkout e links de `main`. A revisão 0.2.0
  está marcada como histórica. A solução inclui os novos guias e baselines.
  A documentação de `Instance` diferencia validação do valor fixo e execução da
  factory, cujo resultado não é validado como URI.

## Validação de Release

A solução completa, incluindo os exemplos, compilou com SDK 10.0.100 sem avisos
ou erros. Os testes em Release passaram nos SDKs 10.0.100 e 11.0.100:

| Projeto | .NET 10 | .NET 11 |
| --- | ---: | ---: |
| Analisadores e API Roslyn | 443 | 443 |
| Geradores HTTP, baselines e paridade de visibilidade | 181 | 181 |
| Runtime ASP.NET e integração HTTP | 111 | 111 |
| Contratos da API pública do runtime | 709 | 709 |
| Runtime e igualdade | 93 | 93 |
| **Total por framework** | **1.537** | **1.537** |

São 3.074 execuções .NET aprovadas, sem falhas ou casos ignorados, além dos 11
casos dos scripts de pacotes e seleção de releases. Os itens da solução, os links
locais dos novos relatórios e a ausência de erros de whitespace também são
conferidos. A baseline pública é a mesma para os dois SDKs.

Os consumidores isolados passaram no .NET 10 e no .NET 11, e novamente no .NET 11
com `runtime-async=on`. Foram verificados conteúdos dos três pacotes, proprietário
único do motor, respostas HTTP/MVC, diagnósticos FORHTTP004/009, análise opt-in e
desativada, resumos em assemblies de referência e consultas pela API de análise.
No SDK 11, os consumidores também aprovaram os cenários C# 15 e 12 consultas de
resumos pela API com Roslyn 5.12.0. Os builds positivos terminaram sem avisos ou
erros; os negativos produziram os diagnósticos esperados.

Os comandos para reproduzir esse recorte, a partir da raiz, são:

```sh
python3 -m unittest discover -s tests/packaging -p 'test_*.py'
python3 scripts/verify-packages.py artifacts/stabilization-2026-12-21/packages --framework net10.0 --framework net11.0
python3 scripts/verify-packages.py artifacts/stabilization-2026-12-21/packages --framework net11.0 --runtime-async
```

A [preparação de pacotes](../publishing.md) descreve build, testes e empacotamento;
o [guia de compatibilidade](../compatibility.md#build-selection) explica a seleção
do SDK 11 pelo diretório `tests/compatibility`. Os consumidores usam caches novos,
fora da árvore do repositório, sem referências aos projetos da biblioteca.

## Identificação dos artefatos

Os três pacotes locais foram produzidos com SDK 10.0.100 em configuração Release,
em `artifacts/stabilization-2026-12-21/packages`. Os hashes SHA-256 identificam o
conteúdo deste conjunto, já que os números ainda são os do checkout:

```text
02ab81a1ef7bf5b1dfae9346f9d2d30a2bf48cc846db768a5755597043b92ed1  FlowOnRails.0.4.0.nupkg
913f0e12199363a921eb6153c968dd3ed68bdf3bcb15512a1fc8be7f01a063ff  FlowOnRails.Analysis.0.4.0.nupkg
d0e5eb3d0f774809b3cb89a6fc0357f8f2fe42b34fbb90c30fa187e98c101e04  FlowOnRails.AspNetCore.0.2.0.nupkg
```

## Limites e decisões de publicação

A validação local não substitui revisão do diff, execução do workflow remoto ou
verificação da apresentação no IDE. O modo `--published-base`, que exige a base
pública do satélite, tem uma finalidade distinta do feed local.

O checkout mantém versões 0.4.0 para base/Analysis e 0.2.0 para ASP.NET, e já existem
tags com esses números. Os artefatos desta estabilização são locais; antes de uma
nova publicação é necessário definir versões novas e a dependência mínima do
satélite. Não se deve republicar conteúdo diferente sob uma versão existente.
