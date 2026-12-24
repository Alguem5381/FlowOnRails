# Revisões independentes — 22/12/2026

## Resultado

Quatro agentes avaliaram separadamente estilo, arquitetura, implementação e
qualidade de uso/comunicação. O objeto foi a árvore de trabalho atual da branch
`release/0.4.0`, incluindo alterações não commitadas e arquivos novos. Os agentes
formaram suas conclusões no código, nos testes e nos guias, sem usar os dossiês
anteriores como roteiro. As preferências AGENTS.md fornecidas pelo usuário foram
aplicadas por dimensão, sem transformar preferências em regras dogmáticas.

A revisão encontrou uma omissão de falhas reais pelo motor de análise, confirmada
em três cenários executados, uma contradição de contrato na documentação e uma
receita de uso local incompleta. Os demais itens são ajustes de comunicação,
legibilidade ou riscos de custo/responsividade sem impacto de desempenho medido.
Não houve achado P1.

O [resumo rápido](2026-12-22-resumo-revisoes-independentes.md) apresenta o estado
atual e links. Este dossiê registra a coleta anterior às correções; as resoluções
e a validação posterior estão no
[relatório de correções](2026-12-22-correcoes-revisoes.md).

A [avaliação posterior de uso real no VS Code](2026-12-22-avaliacao-pratica-vscode.md)
complementa esta revisão com interação na IDE, capturas e consumidores NuGet.
Ela confirmou uma lacuna de cobertura HTTP na configuração padrão de edição
([UXV01](2026-12-22-avaliacao-pratica-vscode.md#uxv01)), além de ajustes de
apresentação/localização. Também verificou o funcionamento das ações de código
e da importação assíncrona. Seus resultados e limites estão registrados
separadamente dos achados estáticos dos quatro agentes.

| ID | Prioridade | Natureza | Objeto |
| --- | --- | --- | --- |
| [IM01](#im01) | P2 | Defeito reproduzido | Efeitos implícitos omitem falhas reais |
| [UX01](#ux01) | P2 | Contradição documental | Fallback HTTP versus Rail não inicializado |
| [UX04](#ux04) | P3 | Receita incompleta, com confirmação dirigida | Motor ausente das referências de analyzer |
| [ST01](#st01) | P3 | Configuração incorreta | Regra de parâmetros de tipo seleciona namespaces |
| [ST02](#st02) | P3 | Melhoria de legibilidade | Argumentos posicionais e regras concentradas em Join |
| [AR01](#ar01) | P3 | Lacuna de cancelamento; custo não medido | Leitura e indexação de metadados |
| [AR02](#ar02) | P3 | Risco de escala; custo não medido | Reprocessamento global do gerador |
| [UX02](#ux02) | P3 | Problema de comunicação | Bastidores de auditoria em guias públicos |
| [IM02](#im02) | P3, opcional | Melhoria de precisão | Fábricas OkAsync/FailAsync |
| [UX03](#ux03) | P3, opcional | Clareza de contrato | Um catálogo por coleção de serviços |
| [UX05](#ux05) | P3, opcional | Descobribilidade | Namespace dos primeiros exemplos async |

## IM01

**P2 — Operadores compostos, incrementos e acessores de eventos podem conservar
um estado que já foi alterado em execução.** Frente: implementação.

Locais: [MethodFlowAnalysis.Operations.cs:137](../../src/FlowOnRails.Analysis/Internal/MethodFlowAnalysis.Operations.cs#L137),
[percurso genérico:359](../../src/FlowOnRails.Analysis/Internal/MethodFlowAnalysis.Operations.cs#L359) e
[HasUnmodeledEffects:320](../../src/FlowOnRails.Analysis/Internal/MethodFlowAnalysis.ControlFlow.cs#L320).

As operações compostas e de incremento avaliam operandos e esquecem o destino,
mas não interpretam o operador sobrecarregado. A atribuição de evento cai no
percurso genérico dos filhos, sem executar seu acessor. A classificação de efeitos
não cobre esses nós. Assim, código de usuário acionado implicitamente pode executar
um callback que altera um Rail capturado sem que o estado rastreado seja invalidado.

Caso mínimo de evento personalizado:

```csharp
using System;
using FlowOnRails;

public sealed record Failure : Error;

public sealed class Trigger
{
    public event Action Run
    {
        add => value();
        remove { }
    }
}

public static class Example
{
    public static Rail Read()
    {
        var trigger = new Trigger();
        var rail = Rail.Ok();
        trigger.Run += () => rail = Rail.Fail(new Failure());

        return rail;
    }
}
```

Os mesmos corpos foram consultados pela API e compilados/executados em um programa
isolado. O motor foi compilado das fontes atuais, sem reescrever bin/obj da solução.

| Cenário | Análise | Execução | Limitação na análise |
| --- | --- | --- | --- |
| `count += 1`, operador sobrecarregado que chama callback | Sem erros conhecidos/desconhecidos; MaySucceed=true | Falha Failure | Callback or local-function effects are not fully tracked |
| `count++`, operador sobrecarregado que chama callback | Sem erros conhecidos/desconhecidos; MaySucceed=true | Falha Failure | Mesma limitação |
| Registro do evento com add executando callback | Sem erros conhecidos/desconhecidos; MaySucceed=true | Falha Failure | Nenhuma |

Nos operadores, o callback é registrado antes de reatribuir `rail = Rail.Ok()`:
a escrita inicial no campo já invalida corretamente os fatos. Essa ordem evita
confundir a lacuna do operador com uma invalidação que o motor já realiza.

**Impacto:** a API pode omitir uma falha real mesmo com HasUnknownErrors=false.
A presença de uma explicação nos dois primeiros casos não corrige esse conjunto
de possibilidades. Propagação da omissão para resumos exportados e verificações
HTTP é uma consequência possível; essas fronteiras não foram executadas nesta rodada.

**Recomendação:** interpretar os métodos implícitos ou invalidar conservadoramente
os valores afetados quando essas operações puderem executar código de usuário.
Cobrir também os setters associados a operações compostas/incrementos. As regressões
devem comparar análise local, execução e resumos exportados, sem exigir precisão
exata quando o comportamento ainda não é modelado.

A lacuna já está em HEAD: os trechos responsáveis não foram introduzidos pelo diff
da estabilização. Critérios AGENTS: validar comportamentos relevantes e seus
consumidores; explicitar premissas e separar fatos de hipóteses.

Evidências: [fonte e instruções](2026-12-22-independent-evidence/README.md#im01--efeitos-implícitos),
[resultados observados](2026-12-22-independent-evidence/effects-results.json).

## UX01

**P2 — O guia ASP.NET recomenda fallback para um estado rejeitado pelo runtime.**
Frente: uso e comunicação. Público: autor de satélite Roslyn integrando ASP.NET.

O passo 3 de [analysis-integration.md:151](../design/analysis-integration.md?plain=1#L151)
manda manter tratamento genérico para erros desconhecidos e não inicialização.
Entretanto, [RailResultExtensions.cs:16](../../src/FlowOnRails.AspNetCore/Translation/Integration/RailResultExtensions.cs#L16)
chama TryUnwrap, cuja validação lança
[InvalidOperationException em RailState.cs:14](../../src/FlowOnRails/RailState.cs#L14).
O [README HTTP:331](../../src/FlowOnRails.AspNetCore/README.md?plain=1#L331) também descreve
Rails não inicializados como erros de programação.

**Impacto:** o integrador pode concluir que default(Rail) será traduzido pelo
catálogo genérico ou implementar uma semântica diferente da oficial.

**Recomendação:** reservar o fallback para erros de domínio desconhecidos e
explicar separadamente que não inicialização é erro de programação. MayBeInvalid
deve manter essa distinção. É correção de documentação, sem mudança de contrato.
Critérios AGENTS: artefatos autossuficientes, informação útil ao consumidor e
consistência entre instruções e comportamento. Contradição confirmada por leitura
cruzada; não se repetiram testes HTTP nesta revisão.

## UX04

**P3 — A receita por referência de projeto omite o motor como analyzer.**
Frente: uso e comunicação. Público: desenvolvedor usando as ferramentas pelo fonte.

O [trecho em Analyzers/README.md:35](../../src/FlowOnRails.Analyzers/README.md?plain=1#L35)
mostra somente o projeto do analisador. O
[sample completo:10](../../samples/FlowOnRails.Analysis.Sample/FlowOnRails.Analysis.Sample.csproj#L10)
fornece explicitamente Analysis como analyzer, além dos code fixes.

Uma comparação em projeto temporário forneceu ao compilador os binários já
compilados correspondentes, sem recompilar projetos do repositório:

| Configuração | Resultado observado |
| --- | --- |
| Somente FlowOnRails.Analyzers como Analyzer | CS8785 e AD0001: FileNotFoundException de FlowOnRails.Analysis; sem FORFLOW001/002 |
| Analysis também registrado como Analyzer | Sem warnings/erros de build; FORFLOW001/002 presentes no SARIF |

**Impacto:** a composição incompleta pode deixar a ferramenta indisponível apesar
de o build da aplicação terminar com sucesso quando warnings não são fatais.

**Recomendação:** incluir a dependência Analysis no exemplo ou identificar o
fragmento como parcial, apontando para o projeto completo. Distinguir os code fixes,
necessários à experiência de edição, da dependência do motor para análise/geração.
Critérios AGENTS: instruções autossuficientes e exemplos verificáveis.

**Limite:** foi reproduzido o carregamento da composição equivalente de binários,
não a receita ProjectReference de ponta a ponta nem a instalação NuGet. O item
nasceu como sugestão cautelosa do agente; a confirmação dirigida sustenta sua
classificação como receita incompleta, sem alegar defeito no pacote NuGet.

Evidências: [instruções](2026-12-22-independent-evidence/README.md#ux04--dependência-do-analisador),
[IDs nos logs SARIF](2026-12-22-independent-evidence/loader-results.json).

## ST01

**P3 — O seletor da regra de parâmetros de tipo aponta para namespaces.**
Frente: estilo.

Em [.editorconfig:311](../../.editorconfig#L311),
`dotnet_naming_symbols.type_parameters.applicable_kinds = namespace` não seleciona
parâmetros de tipo, embora a regra associada peça o prefixo T. Há também uma regra
própria para namespaces. O erro de configuração é confirmado e preexistente em HEAD;
o efeito e a precedência das sugestões na IDE não foram executados.

**Recomendação:** trocar o seletor por `type_parameter`, sem renomear símbolos ou
reformatar código. Critérios AGENTS: nomes compreensíveis e sugestões de IDE
avaliadas pela clareza, com configuração que expresse a intenção real.

## ST02

**P3 — Join reúne muitas regras em uma construção posicional extensa.**
Frente: estilo. Melhoria de legibilidade, sem troca incorreta de argumentos encontrada.

[FlowValue.cs:143](../../src/FlowOnRails.Analysis/Internal/FlowValue.cs#L143)
passa estados, booleanos consecutivos, vínculos, alvos e projeção pela posição.
As linhas 152–155 acumulam testes de compatibilidade e união/limitação de alvos.
A leitura exige consultar repetidamente a assinatura do construtor.

**Recomendação:** argumentos nomeados nessa construção e variáveis de domínio
para os cálculos mais carregados, preservando a semântica. A estrutura já existia;
a estabilização tocou os limites usados nas expressões. Não se recomenda uma
reorganização geral do modelo. Critérios AGENTS: leitura revela a sequência lógica,
nomes explícitos e expressões decompostas quando necessário.

## AR01

**P3 — A leitura de metadados não recebe o token de cancelamento.**
Frente: arquitetura. Lacuna confirmada no desenho; responsividade não medida.

[ErrorFlowAnalysis.cs:121](../../src/FlowOnRails.Analysis/ErrorFlowAnalysis.cs#L121)
chama MetadataSummaries.Read sem token.
[BuildIndex:104](../../src/FlowOnRails.Analysis/Internal/MetadataSummaries.cs#L104)
percorre os atributos do assembly, e
[SummaryCodec.cs:61](../../src/FlowOnRails.Analysis/Internal/SummaryCodec.cs#L61)
percorre variantes sem pontos de cancelamento. O payload individual é limitado,
mas a indexação completa não tem limite equivalente.

**Risco:** em projetos grandes no editor, uma consulta cancelada durante essa fase
pode continuar trabalhando para uma compilação já substituída. Não se demonstrou
travamento nem se mediu duração. Os testes examinados cobrem cancelamento anterior
à consulta, sem confirmar o caso durante indexação/decodificação.

**Recomendação:** passar o token por leitura, indexação e decodificação; verificá-lo
nos laços externos e antes de publicar o índice completo. Preservar a propagação
de OperationCanceledException, sem tratá-la como metadado inválido. Critérios AGENTS:
considerar consumidores e ciclo de vida; escolher validações relacionadas ao risco.

## AR02

**P3 — A granularidade global do gerador amplia o trabalho por edição.**
Frente: arquitetura. Risco de escala, sem lentidão medida.

[ErrorFlowGenerator.cs:24](../../src/FlowOnRails.Analyzers/ErrorFlowGenerator.cs#L24)
combina a compilação com todas as declarações coletadas. Cada execução habilitada
recria o [resolver:58](../../src/FlowOnRails.Analyzers/ErrorFlowGenerator.cs#L58)
e analisa os métodos elegíveis. A construção de
[variantes:83](../../src/FlowOnRails.Analysis/Internal/SummaryBuilder.cs#L83)
executa até 16 análises independentes. Orçamentos por análise não limitam esse
custo agregado por edição.

**Recomendação:** medir primeiro projetos com muitos métodos e uma edição não
relacionada, incluindo uma verificação nos testes incrementais. Somente depois
avaliar reutilização por método e invalidação dos corpos transitivamente chamados.
Cache apenas pelo símbolo seria incorreto: os argumentos e as dependências mudam
os resultados. Não é bloqueador de versão sem medição. Critérios AGENTS: validações
e mudanças proporcionais; não introduzir abstração por preferência estrutural.

## UX02

**P3 — Guias públicos carregam bastidores da avaliação/preparação.**
Frente: uso e comunicação.

Locais: [error-flow.md:176](../error-flow.md?plain=1#L176),
[Analysis/README.md:208](../../src/FlowOnRails.Analysis/README.md?plain=1#L208),
[Analyzers/README.md:366](../../src/FlowOnRails.Analyzers/README.md?plain=1#L366) e
[analysis-integration.md:155](../design/analysis-integration.md?plain=1#L155).

Os trechos identificam modelo, raciocínio e ausência de histórico da auditoria;
explicam que uma validação não é nova auditoria; referem-se a uma etapa de
preparação ou ao que “esta etapa” preserva. Isso exige contexto externo e envelhece
sem que o contrato da API mude.

**Recomendação:** manter nos guias a condição de prévia, limitações e links técnicos
úteis. Deixar identificação e acompanhamento da avaliação em relatórios históricos,
cujo propósito é registrá-los. O problema não é mencionar uma limitação ou fornecer
uma referência útil; é transportar para instruções atuais detalhes de execução
sem função para o leitor. Critérios AGENTS: público e finalidade de cada artefato,
autossuficiência e ausência de bastidores desnecessários no produto/documentação.

## Melhorias opcionais

### IM02

**P3 — Modelar as fábricas Rail.OkAsync/FailAsync.** Frente: implementação.

O [ramo de fábricas:253](../../src/FlowOnRails.Analysis/Internal/MethodFlowAnalysis.cs#L253)
reconhece Ok e Fail. As variantes async podem acabar abertas por ausência de
metadados, enquanto Task.FromResult com a fábrica síncrona é modelado. É sugestão
de precisão: não se demonstrou omissão de falhas ou promessa explícita descumprida,
e esse caso não foi executado nesta rodada. Antes de implementá-lo, comparar os
resultados equivalentes e adicionar regressões relevantes.

### UX03

**P3 — Tornar explícita a existência de um único catálogo por coleção de serviços.**
Frente: uso e comunicação.

[“Register each policy/catalog once”:34](../../src/FlowOnRails.AspNetCore/README.md?plain=1#L34)
pode sugerir que vários catálogos distintos são permitidos, cada um registrado
uma vez. [TranslationServiceExtensions.cs:16](../../src/FlowOnRails.AspNetCore/Translation/Integration/TranslationServiceExtensions.cs#L16)
rejeita qualquer segundo catálogo. Recomenda-se dizer que há uma política e um
catálogo por IServiceCollection e que os mapas compõem esse catálogo. Não se propõe
alterar a exclusividade. Critério AGENTS: explicitar premissas úteis ao consumidor.

### UX05

**P3 — Mostrar o namespace antes dos primeiros exemplos async.**
Frente: uso e comunicação.

O [README:131](../../README.md?plain=1#L131) apresenta a composição de Tasks, mas não informa
`using FlowOnRails.Extensions.Tasks;`. Acrescentá-lo evita depender da IDE ou da
procura por exemplos completos. É melhoria de descobribilidade, não uma alegação
de erro nas assinaturas ou falha geral dos exemplos. Critério AGENTS: incluir
os detalhes técnicos que ajudam a utilizar o artefato.

## Avaliação por frente e limites

- **Estilo:** operações principais do runtime têm saídas antecipadas e retornos
  claros. Comentários do domínio explicam premissas úteis. Não se recomenda impor
  uma reformatação geral. Foram amostrados runtime, quatro famílias async,
  configurações, motor, geradores, analisadores, code fixes e testes recentes.
- **Arquitetura:** caches pertencem à compilação e estado de execução à consulta;
  resultados públicos são imutáveis. As fronteiras entre domínio, metadados e
  adaptadores são coerentes. A duplicação da resolução HTTP entre símbolos Roslyn
  e Type tem uma justificativa prática e testes de paridade; não foi apontada como
  defeito apenas por duplicar regras. Não houve falha estrutural P1/P2 confirmada.
- **Implementação:** foram examinados estado, igualdade, nulabilidade, composição
  async, operações/CFG, chamadas, callbacks, condições, aliases, resumos e partes
  da geração/cobertura HTTP. O agente não identificou defeito no núcleo runtime
  nesse recorte. A omissão IM01 pertence ao motor de análise.
- **Uso e comunicação:** foram lidos README raiz, guias/READMEs de componentes,
  exemplos, XML docs, descritores e code fixes, cruzados com execução/configuração
  no fonte. Contratos abertos, exceções versus erros de domínio, famílias async e
  limites dos code fixes estão, em geral, explicitados.

As revisões dos quatro agentes são estáticas e por amostragem, complementadas
pelas confirmações isoladas de IM01 e UX04. Nessa etapa não se executaram a suíte
completa, benchmarks, IDE, instalação NuGet, links remotos ou renderização de
README no NuGet. A rodada posterior no VS Code verificou IDE e consumidores
NuGet locais; seu escopo consta na avaliação prática vinculada acima. Os resultados
de testes de outra rodada não substituem essas verificações nem foram repetidos
sem motivo. Os avisos de compatibilidade do harness IM01 estão descritos junto às
evidências; não são warnings atribuídos ao build normal da solução.

Nenhum agente editou arquivos. As confirmações foram executadas em /tmp; os
artefatos adicionados ao repositório são este dossiê, o resumo e suas evidências.
As alterações preexistentes foram preservadas. Não houve correções, commits,
envio ao remoto ou publicação nesta revisão.

## Ordem sugerida

1. Corrigir IM01 e proteger análise local e metadados com regressões dos efeitos
   implícitos. Até lá, não considerar este recorte encerrado para uma release.
2. Corrigir UX01 e completar a receita UX04; são mudanças pequenas que evitam
   orientar o consumidor para comportamento ou configuração errados.
3. Corrigir ST01 e retirar os bastidores UX02. Tratar ST02 em edição localizada,
   preservando as regras do domínio.
4. Tratar AR01 com verificação dirigida de cancelamento. Medir AR02 antes de
   adotar cache. Avaliar as três melhorias opcionais conforme usos reais.
