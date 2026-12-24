# Medição incremental do gerador de resumos — 2026-12-22

A edição de uma constante em uma árvore sem métodos elegíveis invalida a entrada
`SummaryMethods` do `ErrorFlowGenerator`. O gerador continua produzindo exatamente
os mesmos atributos, mas percorre novamente os métodos e calcula seus resumos.
O teste incremental agora torna esse comportamento reproduzível com 100 e 500
métodos. Uma redução localizada evita dividir parâmetros por valor que não são
referenciados pelo corpo, sem reutilizar resumos entre compilações. A medição
confirma custo por edição neste cenário; não representa o tempo de resposta de
um editor nem um limite para outros projetos.

## Cenário e reprodução

O teste `SummaryGeneratorScalingTests.UnrelatedEdit_PreservesSummariesAcrossRepeatedCompilations`
cria duas árvores. Uma contém métodos independentes que retornam `Rail`, cada um
com quatro parâmetros booleanos e um corpo curto que escolhe entre sucesso e um
erro conhecido, consultando somente o primeiro parâmetro. A outra árvore contém
somente uma constante inteira. Antes da otimização, `SummaryBuilder` construía
16 variantes, além da análise inicial, por método. Agora constrói duas variantes
e a análise inicial; os outros três parâmetros permanecem desconhecidos nas
guardas, cobrindo integralmente seus valores possíveis.

O `GeneratorDriver` é reutilizado, preservando seu estado incremental entre
a compilação inicial, a mesma compilação sem alteração e três substituições da
árvore da constante.
A análise está habilitada e o acompanhamento das etapas incrementais está ativo.
Cada execução mede apenas `RunGenerators`, com `Stopwatch`; criação da compilação,
assertivas e escrita dos resultados ficam fora do intervalo. Não há limiar temporal
no teste, pois carga da máquina, JIT e coleta de memória afetam esses tempos.

Reprodução a partir da raiz, com SDK e pacotes já disponíveis:

```sh
dotnet test tests/FlowOnRails.Analyzers.Tests/FlowOnRails.Analyzers.Tests.csproj --no-restore --filter 'FullyQualifiedName~SummaryGeneratorScalingTests' --logger 'console;verbosity=detailed'
```

Para obter a amostra sem compilar novamente, acrescente `--no-build` depois de
concluir uma compilação atualizada. Execute a medição sem outros testes ou builds
simultâneos para reduzir interferência.

O teste verifica que a execução sem edição reutiliza a entrada com razão `Cached`.
Em cada edição da constante, registra a razão informada por `SummaryMethods`
e verifica a igualdade textual completa do arquivo de resumos gerado. A razão
observada foi `Modified` nas três edições de cada tamanho. O teste não exige essa
recomputação, permitindo que uma futura otimização preserve a saída com menos
trabalho.

## Resultados locais

Ambiente: Linux x64, AMD Ryzen 5 3500U (4 núcleos, 8 threads), SDK .NET 10.0.116,
runtime dos testes .NET 10.0.16, configuração Debug. Cada execução contém os dois
casos do teste em sequência no mesmo processo. Os tempos são indicativos: as
janelas não foram controladas contra toda a atividade de outros processos,
frequência da CPU, JIT ou coleta de memória.

A amostra anterior foi refeita com os assemblies preservados de uma compilação
anterior à otimização, copiados para `/tmp/results-ar02-before`. A amostra atual
usa os assemblies compilados em `/tmp/results-ar02`. As execuções ocorreram
sequencialmente, depois dos testes dirigidos, sem compilação nos intervalos medidos.
A cópia anterior tinha a instrumentação inicial do mesmo cenário, incluindo uma
assertiva de `Modified`; essa assertiva ficava fora dos intervalos de tempo. A
versão atual apenas registra as razões, sem exigir a recomputação.
As duas amostras antecedem a correção adicional de destinos capturados descrita
como IM03 no [relatório de correções](2026-12-22-correcoes-revisoes.md#implementação-e-clareza).
Portanto, não caracterizam o custo de todas as mudanças do estado final.

| Versão | Métodos | Inicial (ms) | Sem edição (ms) | Edição 1 (ms) | Edição 2 (ms) | Edição 3 (ms) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Antes | 100 | 1947,09 | 39,65 | 299,09 | 295,36 | 266,98 |
| Antes | 500 | 1075,68 | 6,76 | 768,68 | 652,17 | 623,21 |
| Depois | 100 | 1881,84 | 30,97 | 123,17 | 92,11 | 162,71 |
| Depois | 500 | 836,12 | 5,94 | 598,55 | 522,18 | 596,02 |

A mediana das três edições passou de 295,36 para 123,17 ms no cenário com 100
métodos, e de 652,17 para 596,02 ms no cenário com 500. A redução estrutural de
17 para três análises por método é verificada separadamente pelos testes; estes
tempos não isolam o efeito da mudança nem permitem atribuir a ela um percentual
de ganho em aplicações reais. A execução inicial do primeiro caso inclui
preparação que o segundo caso pode reutilizar; não se deve comparar essas duas
execuções iniciais como curva de escala. Não foram medidos memória ou projetos
com dependências transitivas extensas.

## Otimização e limites

`SummaryBuilder` identifica as referências a parâmetros nas operações de todos
os blocos e valores de ramificação do CFG. Um parâmetro passado por valor sem
referências permanece na entrada abstrata desconhecida e não multiplica as
variantes. O corpo não pode consultar um valor que não referencia. Os parâmetros
lidos continuam recebendo o particionamento existente, inclusive o domínio de
tipos de erro e os limites das alternativas.

Funções locais e lambdas podem capturar parâmetros que não aparecem entre os
filhos das operações do CFG externo. Por isso a presença de funções locais no
CFG ou operações de função anônima/local mantém o particionamento anterior para
todo o método. `ref` e `in` também mantêm suas regras, mesmo sem referência
explícita; `out` continua sem partição de entrada. Se nenhum parâmetro precisar
de divisão, o gerador usa somente a análise inicial.

`SummaryPartitionTests` verifica parâmetros lidos e ignorados, CFG vazio,
capturas em lambda e função local, `ref`, `in` e saídas `out`. As verificações de
contagem confirmam a redução esperada e os casos de preservação; os testes de
comportamento comparam erros conhecidos, abertura, sucesso e invalidez da análise
local com os metadados emitidos. Os argumentos ignorados incluem booleanos
conhecidos/desconhecidos, erros concretos/null e rails válidos/inválidos, garantindo
que guardas não divididas continuam aceitando esses argumentos.

O custo agregado de uma edição permanece: todas as seis edições da amostra atual
registraram `Modified` em `SummaryMethods`. O desenho global foi preservado e não
foi introduzido cache. Um corpo sintaticamente igual pode mudar de significado
quando outra árvore altera uma constante, um tipo, uma sobrecarga, um método
chamado ou os metadados referenciados. Reaproveitar apenas pelo símbolo ou pelo
texto do método poderia produzir um resumo incorreto.

`SummaryGeneration_RefreshesSummariesWhenAReferencedConstantChanges` verifica que
alterar uma constante booleana em outra árvore muda o resumo exportado de erro
conhecido para sucesso. `SummaryPartitions_RefreshExportAfterTransitiveBodyEdit`
verifica que alterar um método chamado muda o erro conhecido do chamador,
comparando a análise local com os metadados emitidos antes e depois. Em ambos os
casos o corpo do método consultado permanece intacto.

Uma futura otimização da invalidação deve acompanhar dependências semânticas,
medir projetos reais e preservar esses comportamentos. O teste de escala registra
a granularidade atual sem exigir sua permanência. Esta mudança reduz trabalho
redundante dentro de cada método; não elimina o reprocessamento global nem
estabelece que seu custo seja aceitável para todos os consumidores.

## Cancelamento na leitura de metadados

A leitura e a construção do índice de atributos recebem agora o token da consulta,
assim como a decodificação de valores, variantes e tipos. Há verificações nos
laços e imediatamente antes de devolver o índice imutável que será armazenado.
`OperationCanceledException` continua propagando; não vira uma limitação de
metadados inválidos. O cache recebe somente um índice completo.

Os testes determinísticos verificam cancelamento durante a visita ao último
atributo, depois de entradas anteriores terem sido coletadas; uma nova consulta
reconstrói o índice e as seguintes o reutilizam. Também verificam cancelamento
após a decodificação começar, com nova consulta bem-sucedida, e durante a leitura
recursiva de um tipo de array. Esses testes confirmam propagação e recuperação;
não medem latência de cancelamento de operações internas do Roslyn que não
aceitam token.
