# Publicação no NuGet

O repositório prepara três pacotes independentes. O analisador do pacote base
permanece desativado por padrão. A versão 0.5.0 estabiliza os contratos de
igualdade/nulabilidade e o motor de análise; o satélite 0.3.0 usa o motor fornecido
pela base 0.5.0.

| Pacote | Projeto | Versão alvo | Formato da tag |
|---|---|---|---|
| `FlowOnRails` | `src/FlowOnRails/FlowOnRails.csproj` | `0.5.0` | `v<versão>` ou `<versão>` |
| `FlowOnRails.Analysis` | `src/FlowOnRails.Analysis/FlowOnRails.Analysis.csproj` | `0.5.0` | `analysis/v<versão>` |
| `FlowOnRails.AspNetCore` | `src/FlowOnRails.AspNetCore/FlowOnRails.AspNetCore.csproj` | `0.3.0` | `aspnetcore/v<versão>` |

O pacote base inclui os novos atributos de contrato e metadados. O pacote Analysis
é uma API de desenvolvimento que depende de Roslyn e não da biblioteca de execução.
O pacote base inclui motor, analisador com gerador e correções de editor em
`analyzers/dotnet/cs`, sem dependências NuGet de compilação ou execução.
A análise é ativada com `FlowOnRailsEnableFlowAnalysis=true`.

As [notas da atualização](releases/0.5.0.md) descrevem as mudanças de contrato
e a migração das aplicações existentes.

O pacote ASP.NET inclui seu gerador e o analisador de mapeamentos HTTP em
`analyzers/dotnet/cs`. Sua única dependência NuGet de execução continua sendo a
base, que fornece a única DLL do motor carregada como analyzer. Os projetos internos do analisador, das correções e do
gerador ASP.NET não são publicados separadamente.

## Política do motor de análise

- `FlowOnRails` é o único pacote oficial que instala `FlowOnRails.Analysis.dll`
  em `analyzers/dotnet/cs`. Seus analisadores e code fixes, que usam APIs internas,
  são distribuídos no mesmo pacote e compilados com esse motor.
- `FlowOnRails.AspNetCore` usa somente a API pública do motor recebido pela base
  transitiva. Ele não distribui outra cópia, mesmo quando sua versão ou data de
  publicação difere da base. Desabilitar os diagnósticos opcionais da base não
  remove a DLL necessária ao analisador HTTP.
- `FlowOnRails.Analysis` fornece a API em `lib/netstandard2.0` para ferramentas
  que executam consultas Roslyn. Esse asset não é registrado automaticamente como
  analyzer. Em um conjunto produzido pelo mesmo checkout, sua DLL deve ser idêntica
  à embutida na base; o verificador confere essa condição.
- Correções da base preservam a compatibilidade binária da API pública usada por
  satélites já publicados. As baselines `src/*/PublicAPI.txt` tornam mudanças de
  assinatura, restrições genéricas e nulabilidade explícitas. Mudanças incompatíveis
  exigem uma nova linha de compatibilidade e revisão da dependência do satélite.
- A versão mínima da base vem da referência de projeto do satélite e é confirmada
  no `.nuspec`. Cada release da base deve testar os satélites suportados já
  empacotados; cada release de satélite deve testar a base mínima e as bases mais
  recentes que pretende suportar. Uma faixa NuGet aberta não comprova compatibilidade.

O parâmetro `--base-package` monta um feed temporário com outro `.nupkg` da base,
preservando o binário do satélite. Ele executa o consumidor HTTP, os diagnósticos
de geração e os resumos entre projetos, conferindo também que há exatamente um
motor nos assets restaurados. Por exemplo:

```sh
python3 scripts/verify-packages.py ./artifacts/packages --base-package /path/to/FlowOnRails.0.5.0.nupkg
```

Esse teste não certifica combinações não executadas. Mantenha os artefatos da base
mínima e dos satélites suportados para repetir a matriz antes de cada publicação.
O conjunto suportado desta linha é base 0.5.0 com ASP.NET Core 0.3.0; o satélite
declara 0.5.0 como mínimo. O satélite 0.2.0 embute seu próprio motor e pertence à
linha anterior, base 0.4.0. Não se declara validada sua combinação com a base 0.5.0;
atualize os dois pacotes juntos.
Geradores de terceiros que carreguem a API no mesmo processo precisam coordenar
a versão do motor com o host; o pacote independente não oferece isolamento de loader.

Para conferir somente as baselines públicas:

```sh
dotnet test tests/FlowOnRails.AspNetCore.Generators.Tests --filter FullyQualifiedName~PublicApiBaselineTests
```

O teste grava `FlowOnRails*.PublicAPI.actual.txt` no diretório de saída para
comparação. Ele não modifica as baselines. Revise diferenças deliberadas e atualize
somente os arquivos correspondentes em `src`; passar no teste não comprova, por si
só, compatibilidade de comportamento ou de carregamento entre versões.

## O que dispara cada fluxo

| Evento | CI (`ci.yml`) | Publicação (`cd.yml`) |
|---|---|---|
| Push em `main`, `develop` ou `release/*` | Compila, testa, empacota e verifica consumidores isolados | Não publica |
| Pull request para `main`, `develop` ou `release/*` | Mesma validação | Não publica |
| Tag sem release ou release em rascunho | Não publica | Não publica |
| Release publicada no GitHub | Validação no próprio CD | Publica somente o pacote selecionado pela tag |

O CD faz checkout da tag e executa `scripts/select-release-package.sh` antes da
autenticação. Por exemplo, `v0.5.0` seleciona exclusivamente
`FlowOnRails.0.5.0.nupkg`. A versão da tag deve corresponder exatamente
à versão configurada no projeto, inclusive em pré-releases. Tags desconhecidas e
versões incompatíveis falham. O nome da release não seleciona o pacote.

O fluxo gera os três pacotes para validação, mas envia apenas o arquivo
selecionado, sem curinga. Criar uma release não substitui a auditoria: o workflow
não conhece o resultado dessa revisão, que deve ocorrer antes da publicação.

## Validação dos pacotes

CI e CD executam os testes .NET e os testes do seletor de releases. Depois, geram
os três `.nupkg` e executam `scripts/verify-packages.py`.

O SDK de produção é selecionado pelo `global.json` da raiz: 10.0.1xx, aceitando
atualizações de correção. As ferramentas usam C# 14.0 explicitamente. Os workflows
também instalam SDK 11.0.1xx e executam a suíte no .NET 11 a partir de
`tests/compatibility`, sem mudar os alvos publicados. Veja
[compatibilidade](compatibility.md) para os cenários C# 15 e os requisitos do Roslyn.

O verificador executa estas etapas:

- Confere README, documentação XML, licença, frameworks e dependências reais.
- Confere as DLLs de compilação e a configuração de ativação do analisador.
- Confere que o satélite recebe apenas uma cópia do motor, pertencente à base.
- Copia os consumidores de `tests/packaging` para fora do repositório e restaura
  em um cache novo, usando apenas `PackageReference`.
- Executa sucesso/falha da base e respostas HTTP/MVC do satélite; status inválido
  deve produzir `FORHTTP004` e um erro visível sem mapa deve produzir `FORHTTP009`
  pelas ferramentas empacotadas. Repete a verificação HTTP com um handler externo
  cujo produtor exporta o resumo e com uma resposta genérica intencional.
- Verifica exportação e leitura de resumos entre dois projetos, FORFLOW001/002/003
  com ativação explícita, além da ausência de diagnósticos e metadados no modo padrão.
- Usa a API pública em uma compilação Roslyn, incluindo um contrato aberto.
- Repete os consumidores em .NET 10 e .NET 11; no 11, verifica recursos C# 15
  e a API com o compilador do SDK. Uma execução adicional ativa `runtime-async`.
- Confere que os consumidores de aplicação não recebem Roslyn ou o motor como
  dependências de execução. O consumidor da API é uma ferramenta e precisa de Roslyn.

Para releases do ASP.NET, uma segunda execução com `--published-base`
restaura a base exclusivamente do NuGet público. Assim, depender de uma versão
que só existe localmente impede a publicação antes da autenticação. A base 0.5.0
precisa ser publicada primeiro. A API Analysis pode ser publicada independentemente;
ela é destinada aos desenvolvedores dos satélites.

Para repetir a validação localmente, a partir da raiz:

```sh
dotnet restore FlowOnRails.slnx
dotnet build FlowOnRails.slnx -c Release --no-restore
dotnet test FlowOnRails.slnx -c Release --no-build --no-restore
python3 -m unittest discover -s tests/packaging -p 'test_*.py'
dotnet pack src/FlowOnRails/FlowOnRails.csproj -c Release --no-build --no-restore --output ./artifacts/packages
dotnet pack src/FlowOnRails.Analysis/FlowOnRails.Analysis.csproj -c Release --no-build --no-restore --output ./artifacts/packages
dotnet pack src/FlowOnRails.AspNetCore/FlowOnRails.AspNetCore.csproj -c Release --no-build --no-restore --output ./artifacts/packages
python3 scripts/verify-packages.py ./artifacts/packages
python3 scripts/verify-packages.py ./artifacts/packages --framework net10.0 --framework net11.0
python3 scripts/verify-packages.py ./artifacts/packages --framework net11.0 --runtime-async
bash scripts/select-release-package.sh v0.5.0
# Depois que a base 0.5.0 estiver publicada:
python3 scripts/verify-packages.py ./artifacts/packages --published-base
```

Use um diretório de saída sem versões antigas dos mesmos pacotes. A validação
requer os SDKs .NET 10.0.1xx e 11.0.1xx, Python 3 e uma porta temporária de loopback.
Os pacotes FlowOnRails
vêm da pasta local no modo padrão; o consumidor da API restaura dependências Roslyn
do NuGet. `--tooling-dependency-feed <fonte>` permite indicar um feed alternativo,
inclusive uma pasta de arquivos `.nupkg` para uma execução sem rede. O modo
`--published-base` exige acesso ao NuGet público.

## Configuração do acesso

O workflow usa [NuGet Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing)
com `NuGet/login@v1`, obtendo uma credencial temporária após as validações.

| Campo da política NuGet | Valor esperado |
|---|---|
| Conta proprietária | `alguem5381` |
| GitHub Repository Owner | `Alguem5381` |
| Repository | `FlowOnRails` |
| Workflow File | `cd.yml` |
| Environment | Em branco, pois o job não declara um environment |
| Pacotes permitidos | Os três identificadores acima, por exemplo com `FlowOnRails*` |
| Operações | Novas versões e criação dos novos pacotes |

O job mantém `id-token: write`. Uma política limitada à base ou apenas a novas
versões não autoriza a criação dos novos pacotes. Confira o escopo da política
externa da conta NuGet antes da release.

## Procedimento após a auditoria

1. Resolver os achados, revisar API pública, documentação e versões finais.
2. Enviar os commits revisados, obter CI aprovado e integrar à `main`.
3. Conferir o escopo da política NuGet e a disponibilidade das versões.
4. Publicar a base com a tag `v0.5.0` e conferir sua disponibilidade no NuGet.
5. Publicar a API separadamente com `analysis/v0.5.0`, quando desejado.
6. Publicar o satélite separadamente, quando sua própria versão estiver revisada.

Cada publicação exige sua própria release. O envio de uma versão já existente
falha; o workflow não ignora o conflito. A validação local não substitui a execução
real da autenticação e do envio no GitHub Actions.

Referência: [evento release no GitHub Actions](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows#release).

## Histórico de diagnósticos

Os arquivos `AnalyzerReleases.Shipped.md` registram as regras presentes nas tags
existentes: FORFLOW001–003 em `v0.3.0`, FORHTTP001–008 em `aspnetcore/v0.1.0` e
FORHTTP009–010 em `aspnetcore/v0.2.0`. Alterações futuras de IDs, categoria,
severidade ou remoção entram primeiro em `AnalyzerReleases.Unshipped.md`; mover
essas entradas para o histórico exige a definição da versão correspondente.
Mudanças de precisão sem alterar descritores são descritas no CHANGELOG.
