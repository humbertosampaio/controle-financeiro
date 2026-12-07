# Só existe para o Dependabot observar a imagem do Seq (ecossistema docker). Ao mudar a tag,
# atualize também SeqImagem.cs: um teste de integração confere que os dois batem.
FROM docker.io/datalust/seq:2026.2.17775
