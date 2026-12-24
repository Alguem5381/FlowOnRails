# Evidências da revisão independente de 22/12/2026

Estes arquivos reproduzem verificações dirigidas da revisão, fora dos projetos
de produção e da suíte de testes. Os resultados registram o estado da árvore
analisada; não são testes de regressão incorporados à solução.

## IM01 — efeitos implícitos

`Program.cs.txt` contém os três casos, consulta a API de análise e compila/executa
os mesmos corpos. `Review.csproj.txt` compila as fontes atuais do motor em um
aplicativo isolado net10.0 e usa o runtime FlowOnRails já compilado em Release.
`effects-results.json` preserva os resultados observados.

Para reproduzir, copie os dois arquivos para uma pasta temporária como
`Program.cs` e `Review.csproj`, copie o `global.json` da raiz e execute nessa pasta:

```sh
dotnet run --project Review.csproj -p:RepositoryRoot=/caminho/FlowOnRails -p:RoslynDirectory=/caminho/dotnet/sdk/10.0.100/Roslyn/bincore --disable-build-servers -p:UseSharedCompilation=false
```

Ajuste os dois caminhos. A execução registrada usou SDK 10.0.116 e as DLLs Roslyn
do SDK 10.0.100, sem compilar projetos do repositório. O shim `NotNullWhenAttribute`
da API netstandard conflita com o atributo nativo quando compilado nesse aplicativo
net10.0: o harness emitiu CS0436, sem erros de compilação. Isso não é um warning
observado no build normal da biblioteca nem a causa da divergência de estados.
Não se verificaram aqui os resumos exportados ou a repercussão nos endpoints HTTP.

## UX04 — dependência do analisador

Em outra pasta temporária, copie `Loader.csproj.txt` como `Loader.csproj`,
`LoaderSubject.cs.txt` como `Subject.cs` e o `global.json`. Use binários Release
já disponíveis no repositório e execute, na sequência:

```sh
dotnet build Loader.csproj -p:RepositoryRoot=/caminho/FlowOnRails -p:IncludeEngine=false --disable-build-servers -p:UseSharedCompilation=false
dotnet build Loader.csproj -p:RepositoryRoot=/caminho/FlowOnRails -p:IncludeEngine=true -t:Rebuild --disable-build-servers -p:UseSharedCompilation=false
```

`loader-results.json` contém os IDs encontrados nos dois logs SARIF. Apenas os
binários fornecidos como Analyzer diferem entre as configurações. Sem o motor,
CS8785 e AD0001 indicaram FileNotFoundException de FlowOnRails.Analysis. Com o
motor, apareceram FORFLOW001/002 e o build terminou sem warnings ou erros. CA1050
está registrado no SARIF por causa das classes no namespace global do caso mínimo;
é alheio ao carregamento.

Esta é uma comparação da composição de binários resultante da receita. Não foi
executado o ProjectReference do guia de ponta a ponta, nem uma instalação NuGet.
