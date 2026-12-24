# Revisões independentes — leitura rápida

As correções dos achados de implementação, estilo, documentação e apresentação
foram aplicadas. O [relatório de correções](2026-12-22-correcoes-revisoes.md)
reúne as decisões, a validação e os limites que continuam relevantes.

A [preparação da release em 23/12](2026-12-23-release-readiness.md) registra
as versões novas e a validação completa posterior em .NET 10 e .NET 11.

| Tema | Resultado | Detalhes |
| --- | --- | --- |
| Solidez e precisão | Efeitos de operadores, setters e eventos passam a abrir o resultado conservadoramente; fábricas async seguem o modelo síncrono. | [Implementação](2026-12-22-correcoes-revisoes.md#implementação-e-clareza) |
| Cancelamento e clareza | Leitura de metadados recebe cancelamento; Join e regra de parâmetros de tipo foram corrigidos. | [Implementação](2026-12-22-correcoes-revisoes.md#implementação-e-clareza) |
| Custo do gerador | Partições de parâmetros não usados são evitadas, preservando invalidação semântica global. Há medições exploratórias e regressões de dependências externas. | [Desempenho](2026-12-22-correcoes-revisoes.md#desempenho-do-gerador) |
| Integração | Receita ProjectReference completa, contrato de default corrigido, um catálogo por coleção e imports async explícitos. | [Uso e integração](2026-12-22-correcoes-revisoes.md#uso-integração-e-apresentação) |
| VS Code | Mensagens compactas, status sublinhado no argumento e ação de switch com aviso sobre corpos a implementar. Configurações de escopo e apresentação explicadas. | [Verificação visual](2026-12-22-fixes-evidence/README.md) |
| Validação | Testes dos componentes, consumo de pacotes, ProjectReference e interação real na IDE. | [Resultados e limites](2026-12-22-correcoes-revisoes.md#validação) |

O aviso HTTP continua dependendo de `fullSolution` para análise durante a edição
no VS Code; o build permanece a confirmação de cobertura. A lista Problems pode
ocultar informações por configuração da extensão C#, embora hover e ações existam.
Esses comportamentos do host estão documentados, sem alterar o perfil do usuário.

O gerador ainda reprocessa métodos quando a compilação muda. Reutilização por
texto ou símbolo sem rastrear dependências poderia exportar resultados incorretos.
A redução de partições evita trabalho desnecessário sem introduzir esse risco.

Para consultar as reproduções anteriores às correções:
[dossiê das quatro revisões](2026-12-22-dossie-revisoes-independentes.md),
[avaliação original no VS Code](2026-12-22-avaliacao-pratica-vscode.md) e
[evidências estáticas](2026-12-22-independent-evidence/README.md).

Sem commits ou publicação. A revisão e seus testes não certificam ausência de
outros defeitos no repositório.
