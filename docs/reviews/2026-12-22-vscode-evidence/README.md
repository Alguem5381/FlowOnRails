# Evidências do uso real no VS Code

Esta pasta acompanha a
[avaliação prática](../2026-12-22-avaliacao-pratica-vscode.md). As imagens são
capturas reais de uma janela de VS Code em desktop oculto, sem montagem ou
alteração da apresentação. Os arquivos `.cs.txt` e `.csproj.txt` preservam fontes
dos consumidores, não são código de produção nem testes incorporados à solução.

## Ambiente

As versões, configurações comparadas, dimensões, hashes dos pacotes e das imagens
estão em [environment-and-results.json](environment-and-results.json).
Foram usados os pacotes locais de `artifacts/stabilization-2026-12-21/packages`.
Os consumidores receberam os analisadores pelo NuGet; não houve ProjectReference
para projetos do repositório.

O perfil temporário tinha apenas as extensões C# e .NET Install Tool, além das
extensões internas do VS Code. Não havia ReSharper, C# Dev Kit ou Error Lens.
Não se deve comparar essas telas com uma IDE que usa outro servidor C# sem
registrar essa diferença.

## Repetir os percursos

1. Crie uma pasta temporária fora do repositório. Copie `core-project.csproj.txt`
   como `Consumer.csproj` e `core-before-actions.cs.txt` como `Program.cs`.
   Para restauração, indique como fonte o diretório dos dois pacotes locais e
   escolha uma pasta temporária de cache NuGet. Não reutilize bin/obj da solução.
2. Abra essa pasta em VS Code com um perfil separado e a extensão Microsoft C#.
   Espere o carregamento/restauração. O csproj preservado já contém
   `FlowOnRailsEnableFlowAnalysis=true`; remova essa propriedade para repetir
   também o estado sem opt-in.
3. Com `reportInformationAsHint=true` e escopo `openFiles`, consulte o hover de
   `CustomerReader.Read`. Em seu nome, abra Quick Fix (`Ctrl+.`) e aplique
   ResultsWith. O resultado correspondente é `core-after-resultswith.cs.txt`.
   A interface deve continuar aberta para erros adicionais.
4. No keyword switch, aplique Add cases for known errors. Compare com
   `core-after-switch.cs.txt`: o fallback continua presente e o novo caso lança
   NotImplementedException até ser implementado. Depois de atualizar, a ação
   de completar casos não deve continuar disponível sem casos ausentes.
5. Acrescente `async-after-import.cs.txt` como `AsyncJourney.cs`. Remova o using
   de Tasks e digite Map no receptor `pending`: o autocomplete deve sugerir
   MapAsync. Use MapAsync e abra Quick Fix para importar o namespace. Map não é
   um operador válido nesse receptor; seu erro não indica falha de importação.
6. Para observar os resumos na lista, compare
   `dotnet.diagnostics.reportInformationAsHint=false`, reiniciando o servidor C#
   quando solicitado. A captura `02-information-panel.png` inclui CA1050 do
   analisador .NET; esses itens não são FORFLOW.
7. Em outra pasta, copie `http-project.csproj.txt` como `HttpConsumer.csproj`,
   `http-program.cs.txt` como `Program.cs` e `http-before-map.cs.txt` como
   `ApiProblems.cs`. Restaure pela mesma fonte local e abra os dois arquivos C#.
   Com escopo openFiles, confira a ausência de FORHTTP009 no editor; compile o
   consumidor para conferir o aviso. Não há opt-in de fluxo no csproj HTTP.
8. Compare `dotnet.backgroundAnalysis.analyzerDiagnosticsScope=fullSolution`,
   reiniciando o servidor C#. FORHTTP009 deve aparecer sobre o endpoint.
   Substitua o catálogo por `http-after-map.cs.txt` pelo editor e salve: o aviso
   deve desaparecer e a compilação não deve mais emiti-lo.
9. Para FORHTTP004, use `http-invalid-status.cs.txt` como catálogo. O status
   inválido está na linha 5; o diagnóstico observado aponta o método na linha 6.
   Corrija somente o número e salve, esperando o gerador atualizar.
10. Para conferir a resposta real, execute o consumidor HTTP em uma porta livre
    de localhost. `GET /customer` deve retornar o JSON preservado em
    `http-fallback.json` antes do mapa e `http-mapped.json` depois. Encerre o
    processo após a consulta. F12 em AddApiProblems permite observar o registro
    gerado, como na captura 15.

Os nomes completos das configurações e seus valores padrão estão no manifesto
da versão de C# usada. No modo Balanced, o host agenda geradores após ações
explícitas, como salvar; aguarde sua atualização antes de classificar um
diagnóstico transitório como persistente. Tempos de inicialização não foram
medidos nem utilizados como achados de desempenho.

## Verificações funcionais preservadas

- Core após importar Tasks: compilação sem warnings ou erros, incluindo o ramo
  `TryUnwrap` que acessa `value.Length`.
- HTTP com catálogo válido para outro erro: um FORHTTP009 e nenhum erro de build;
  resposta genérica 500.
- HTTP com o mapa do erro retornado: build sem warnings ou erros; resposta 404
  com título configurado.
- Switch com `DeniedReader` retornando AccessDenied: resultado `-2` antes da ação
  e NotImplementedException depois. Para repetir, use os fontes antes/depois e
  uma implementação de ICustomerReader que retorne AccessDenied, invocando
  `Checkout.Handle` e capturando a exceção. O resultado executado está em
  `switch-runtime-results.json`.

Os JSON HTTP são respostas efetivamente recebidas em localhost. As compilações
dirigidas e o teste de execução não substituem a suíte completa do projeto.
Os diagnósticos FORFLOW/FORHTTP extraídos dos relatórios de compilação estão em
[build-diagnostics.json](build-diagnostics.json).
As capturas mostram apenas os percursos descritos, não certificam todos os
diagnósticos, temas, tamanhos de janela ou recursos de acessibilidade.
