# Auditoria do analisador e da API

Auditoria iniciada em 12/11/2026 por autorização explícita do usuário, que decidiu
usar os 15% restantes da cota semanal. Agente: `/root/api_and_analyzers_audit`.

Configuração aplicada na criação: modelo `gpt-6-astra`, raciocínio `high`, agente
sem histórico da conversa (`fork_turns: none`). Sem agentes adicionais.

O escopo foi ampliado pelo usuário para incluir as mensagens e ações vistas na
IDE, a clareza dos algoritmos/comentários e a ergonomia da API pública destinada
a ferramentas satélites. O agente deve criar e executar um analisador de exemplo
que encontra erros conhecidos sem mapeamento em controllers, usando apenas a
API pública e símbolos Roslyn. O experimento fica separado da implementação
ASP.NET; a auditoria não inclui correções de produção ou publicação.

Relatório previsto: `docs/reviews/2026-11-12-analysis-api-audit.md`.
Experimento previsto: `tests/FlowOnRails.Analysis.AuditExample/`.

## Conclusão

Auditoria concluída após a retomada autorizada pelo usuário. O limite de uso
interrompeu a primeira execução; o mesmo agente retomou os arquivos preservados.
O relatório e o experimento foram entregues nos caminhos acima, com instruções
em `tests/FlowOnRails.Analysis.AuditExample/README.md`.

Quatro defeitos foram confirmados: efeitos ignorados no receptor de atribuições;
refinamento genérico que omite alternativas nos metadados; resumo de Task nulo
que causa AD0001; e ação de switch que insere um braço inalcançável quando há
cobertura por interface. Nenhuma correção de produção foi feita nesta auditoria.

A suíte existente passou com 315 testes. O experimento final terminou com código
zero, reproduzindo os quatro defeitos; o consumidor do compilador emitiu os dois
AUDIT001 esperados, sem AD0001 no cenário normal. Corrigir os achados antes de
publicar ou integrar o motor ao gerador HTTP.

## Correções após a auditoria

Os quatro achados foram corrigidos e convertidos em regressões, junto a melhorias
de mensagens e ao preflight público CanAnalyze. O acompanhamento está em
`docs/reviews/2026-11-12-analysis-api-fixes.md`. A solução passou com 1.295 testes,
incluindo 337 do analisador/API; o exemplo e o consumidor do compilador validam
o comportamento corrigido. Isso não representa uma nova auditoria independente
ou autorização para publicação.

Intenção transmitida, junto aos critérios acima e instruções de código, sem
explicar a arquitetura ou as decisões da implementação:

> Audite a lógica e a compreensão do analisador de erros do FlowOnRails. Ele deve
> informar quais tipos de Error podem alcançar uma saída normal como falha de
> Rail/RailFor, distinguindo conjuntos conhecidos de parcelas abertas e limitações
> de análise. Erros recuperados ou valores de sucesso que são Error não devem ser
> confundidos com falhas retornadas. Contratos de interface e destinos desconhecidos
> permanecem abertos. A análise atravessa métodos e assemblies sem criar dependências
> entre camadas. Revise também a geração/leitura de metadados e a clareza do código.
> Procure exemplos concretos de resultados incorretamente fechados, erros omitidos,
> efeitos de chamadas mal propagados e falhas de convergência. Execute testes ou
> crie reproduções quando necessário. Não altere a implementação: entregue achados
> priorizados com evidência e sugestões de melhoria de compreensão.
