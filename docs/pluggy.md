# Consumo e cotas da Pluggy

Consulta rápida do que a sincronização pede à Pluggy e de quais limites valem para esses pedidos. As regras do adaptador ficam no `CLAUDE.md` de `src/ControleFinanceiro.Infrastructure.Pluggy`; este documento é a referência que elas apontam.

Fontes:

- [Operational Rate Limits](https://docs.pluggy.ai/en/docs/open-finance/rate-limits): as cotas mensais da rede Open Finance e os sinais de cota esgotada.
- [Credit Card Bills](https://docs.pluggy.ai/en/docs/products/credit-card-bills): as faturas do cartão.
- [Rate Limits](https://docs.pluggy.ai/en/docs/reference/rate-limits): os limites por minuto da API da Pluggy.

## As duas camadas

- **Pluggy ↔ banco (rede Open Finance):** as cotas mensais, que não são da Pluggy. Valem por CPF/CNPJ + instituição + produto (cartão, conta, investimento, empréstimo), e não por item, nem por cartão, nem por aplicação cliente. Itens repetidos do mesmo CPF na mesma instituição dividem a cota. Elas contam as buscas que a Pluggy faz na instituição: uma na criação do item e uma por dia, na atualização automática.
- **Nós ↔ Pluggy (a API dela):** só limites por minuto, por IP e por endpoint (360 por minuto na maioria dos GETs, 20 no `PATCH /items/{id}`), com 429 e `Retry-After` de 60.

## As chamadas de uma sincronização

Tiradas do `FontePluggy`, pelo `PluggyClient`:

- **por conexão configurada** (`Pluggy:Itens`): o item (`GET /items/{id}`) e as contas dele (`GET /accounts`);
- **por conta e por cartão**: as transações do período (`GET /v2/transactions`, todas as páginas do cursor);
- **por cartão**: as faturas (`GET /bills`), uma vez, e só quando alguma transação do período é de fatura fechada (`FaturasPluggy.TemFaturaFechada`).

Quem dispara a sincronização: o `POST usuarios/{id}/sincronizacoes` da API, o worker e a ferramenta `sincronizar_open_finance` do servidor MCP.

## Cotas mensais da rede Open Finance

Por CPF + instituição + produto:

| Produto | Dado | Cota por mês |
|---|---|---|
| Cartão | faturas e as transações delas (na criação e uma vez por dia) | 30 |
| Cartão | lista e detalhes (a cada 7 dias) | 4 |
| Cartão | limites | 240 |
| Cartão | transações recentes | 240 |
| Cartão | transações antigas | 4 |
| Conta | lista e detalhes | 4 |
| Conta | saldo | 420 |
| Conta | transações de 1 a 6 dias atrás | 240 |
| Conta | transações de 7 a 365 dias atrás | 4 |

## Sinais de cota esgotada

- O item em `PARTIAL_SUCCESS` com o warning `004` e "(HTTP 423)" na mensagem: a cota mensal acabou e volta no dia 1º do mês seguinte.
- "(HTTP 429)" no mesmo warning: a instituição limitando por minuto, sem consumir cota.

## Na prática

- O dado novo chega no máximo uma vez por dia: o MeuPluggy atualiza o item uma vez por dia e não deixa forçar.
- Ler mais vezes (o worker, o `POST` manual, a ferramenta MCP, os testes) devolve o mesmo dado e, pela leitura da documentação, não gasta cota.
- Ressalva: a documentação não diz com todas as letras que o `GET /bills` fica de fora. Ela só aponta como consumidor de cota o saldo em tempo real (`GET /accounts/{id}/balance`). Por isso o `TemFaturaFechada` continua evitando o `/bills` sem fatura no período, como economia.
