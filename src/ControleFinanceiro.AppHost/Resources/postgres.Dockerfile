# Só existe para o Dependabot observar a imagem do Postgres (ecossistema docker). Ao mudar a tag,
# atualize também PostgresImagem.cs: um teste de integração confere que os dois batem. Uma major
# nova não sobe sobre o volume local da anterior (ver a seção Dependabot do docs/harness.md).
FROM docker.io/library/postgres:19.0
