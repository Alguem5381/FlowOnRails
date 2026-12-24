# Resumo da análise do FlowOnRails

A próxima atualização deve começar pela estabilidade dos analisadores. O runtime passou nos testes existentes, mas reproduções novas encontraram falhas em situações que a suíte ainda não cobre. Foram registrados **18 achados**, distinguindo bugs reproduzidos, inconsistências, riscos e manutenção, além de **10 propostas de evolução**.

[Dossiê completo](2026-11-30-dossie-repositorio.md) · [Código das reproduções](2026-11-30-evidencias/Program.cs) · [Resultados observados](2026-11-30-evidencias/resultado.txt)

## Corrigir primeiro

| Prioridade | Achado | Efeito |
|---|---|---|
| P1 | [B01 Corpo de outro projeto](2026-11-30-dossie-repositorio.md#b01) | O analisador HTTP lança AD0001 ao abrir árvore externa recebida via CompilationReference |
| P1 | [B02 Metadados inconsistentes](2026-11-30-dossie-repositorio.md#b02) | A API de análise lança IndexOutOfRangeException em vez de retornar contrato aberto; reprodução usa payload construído |
| P2 | [B03 Argumentos nomeados](2026-11-30-dossie-repositorio.md#b03) | Reordenar handler e pattern retira o warning de mapa HTTP ausente |
| P2 | [B04 Switch em função local](2026-11-30-dossie-repositorio.md#b04) | A consulta que oferece casos conhecidos deixa de encontrar o erro local |
| P2 | [A01 Nulabilidade de Match](2026-11-30-dossie-repositorio.md#a01) | Resultado nullable é aceito no rail não tipado e gera warning no tipado |

Os cinco comportamentos acima foram reproduzidos. O dossiê apresenta causas, fontes e critérios de aceite; nenhuma correção foi aplicada à implementação.

## Preparar a arquitetura para crescer

- [R01 Dividir o analisador HTTP em fases](2026-11-30-dossie-repositorio.md#r01): separar leitura semântica, modelo de aplicações, resolução de políticas e diagnósticos. Evitar uma reescrita geral.
- [R02 Comparar política runtime e estática](2026-11-30-dossie-repositorio.md#r02): a mesma regra existe em duas representações; testes diferenciais devem preceder uma abstração compartilhada.
- [R03 Medir geração incremental](2026-11-30-dossie-repositorio.md#r03) e [R04 custo total e cancelamento](2026-11-30-dossie-repositorio.md#r04): há motivos estruturais para investigar escala, mas não foi demonstrada lentidão por benchmark.
- [R05 Documentar invariantes e protocolo](2026-11-30-dossie-repositorio.md#r05) e [R06 comparar fronteiras nos testes](2026-11-30-dossie-repositorio.md#r06): fonte/PE/CompilationReference, método/lambda/função local e formas equivalentes de chamadas.
- [P01 Definir compatibilidade entre versões dos pacotes](2026-11-30-dossie-repositorio.md#p01): a DLL Analysis é distribuída por mais de um pacote; conflito de carregamento permanece um risco, não um bug confirmado.

## Padronização e documentação

Publicar a [matriz de operações async](2026-11-30-dossie-repositorio.md#a02), decidir o propósito de [Discover](2026-11-30-dossie-repositorio.md#a03), atualizar o [contrato de versão e changelog](2026-11-30-dossie-repositorio.md#d01) e corrigir [descrições XML e contratos de borda](2026-11-30-dossie-repositorio.md#d02).

Ajustar [EditorConfig e estilo](2026-11-30-dossie-repositorio.md#s01) apenas nos trechos trabalhados. Tornar explícita a [validação feita pela leitura descartada de IsSuccess](2026-11-30-dossie-repositorio.md#s02). A repetição entre Task e ValueTask não justifica, por si só, uma abstração complexa.

## Ideias para a próxima atualização

Prioridade sugerida:

1. [F07 Laboratório de robustez](2026-11-30-dossie-repositorio.md#f07), junto às correções, e [F08 benchmarks](2026-11-30-dossie-repositorio.md#f08) antes de otimizações.
2. [F01 MatchAsync que aguarda callbacks](2026-11-30-dossie-repositorio.md#f01), [F02 diagnósticos de uso perigoso de async](2026-11-30-dossie-repositorio.md#f02) e [F09 exemplos por domínio](2026-11-30-dossie-repositorio.md#f09).
3. Conforme demanda: [F03 Traverse e sequência async](2026-11-30-dossie-repositorio.md#f03), [F04 validação acumulativa](2026-11-30-dossie-repositorio.md#f04) e [F10 observabilidade opcional](2026-11-30-dossie-repositorio.md#f10).
4. Projetos maiores: [F05 explicação da origem dos erros](2026-11-30-dossie-repositorio.md#f05) e [F06 catálogo HTTP com OpenAPI](2026-11-30-dossie-repositorio.md#f06).

## O que foi verificado

**1.397 testes .NET e seis testes Python passaram.** Os três pacotes Debug foram produzidos e sua estrutura foi validada. O consumidor isolado do núcleo passou; o consumidor ASP.NET compilou, mas sua execução foi interrompida pela restrição do ambiente à abertura de sockets. As etapas posteriores desse verificador não foram concluídas.

.NET 11, benchmarks e a interface das ações de IDE não foram verificados. Os achados reproduzidos usam .NET 10/Roslyn 5.0. As mudanças preexistentes foram preservadas; não houve commit nem publicação. Consulte o [registro de validação e limites](2026-11-30-dossie-repositorio.md#validação-executada) antes de usar esta análise como base para uma release.
