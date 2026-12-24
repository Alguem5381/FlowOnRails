# Evidências da preparação da release

[validation.json](validation.json) registra versões, totais dos testes, etapas,
seleção das tags e hashes dos pacotes e logs. O estado é anterior aos commits,
CI remoto e publicação. O [relatório de preparação](../2026-12-23-release-readiness.md)
explica a sequência restante e os limites.

- [Build completo .NET 10](build-net10.txt)
- [Suíte completa .NET 10](test-net10.txt)
- [Suíte completa .NET 11](test-net11.txt)
- [Testes dos scripts](test-packaging-scripts.txt)
- [Consumidores em .NET 10 e .NET 11](consumers-net10-net11.txt)
- [Consumidores com runtime async](consumers-runtime-async.txt)

Os pacotes usam as versões novas 0.5.0/0.3.0. Os testes dos scripts usam versões
sintéticas próprias para verificar o seletor e a estrutura de arquivos; números
antigos no log desses testes não indicam publicação de versões antigas.

O README do pacote base foi atualizado depois das execuções funcionais. O NuGet
também regenerou seus metadados de relacionamentos e propriedades; os binários
testados permaneceram idênticos e a estrutura foi conferida novamente. Os dois
conjuntos de hashes constam nos metadados. O CD produzirá seus próprios pacotes
a partir das tags definitivas.
