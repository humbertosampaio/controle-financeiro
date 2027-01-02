# Consumo e cotas da Pluggy

Consulta rápida do que a sincronização pede à Pluggy, de quais limites valem para esses pedidos, do que ela lê da contraparte e da operação de investimento e do que confere no total das faturas. As regras do adaptador ficam no `CLAUDE.md` de `src/ControleFinanceiro.Infrastructure.Pluggy`; este documento é a referência que elas apontam.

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

O período padrão alcança 12 meses, mas o escolhido pode começar antes: a Pluggy colhe até 12 meses ao criar a conexão, acumula o que vem depois e devolve o que tiver do período pedido. A fatura que começa antes do período ou fecha depois dele fica de fora, para não ser gravada cortada: ela entra num período que a cubra inteira. Da mais antiga da lista da Pluggy não se sabe o começo, e da sem fechamento, nenhuma das pontas: elas entram, e podem vir só com parte das transações.

Quem dispara a sincronização: o `POST sincronizacoes` da API, o worker e a ferramenta `sincronizar_open_finance` do servidor MCP.

## A contraparte da transação da conta

O `paymentData` da transação da conta diz se a contraparte é o próprio titular e, nesse caso, em que banco ela está. Ele pode faltar ou vir incompleto, e isso nunca impede a importação.

| Campo | Uso |
|---|---|
| `payer` e `receiver` | Na saída, o titular da conta é o `payer`, e a contraparte, o `receiver`; na entrada, o contrário. A transação de valor zero não tem contraparte a ler |
| `documentNumber.value`, dos dois | Os dois são comparados, com ou sem máscara: iguais, a mesma titularidade; diferentes, outra. Ausente, mascarado ou inválido em qualquer dos lados, a titularidade fica não informada. O documento não é gravado, nem vai para o log ou para uma mensagem de falha |
| `routingNumberISPB`, da contraparte | O banco dela, lido só na mesma titularidade. Ausente ou malformado, o banco fica não informado |
| `name`, `accountNumber`, `branchNumber`, `routingNumber` e o resto do `paymentData` | Descartados |

O texto da contraparte continua vindo do `descriptionRaw`. As invariantes estão no [modelo de domínio](modelo-de-dominio.md#importação-de-um-extrato-ou-de-uma-fatura).

## A operação de investimento da transação da conta

Dois campos dizem se a transação da conta é de investimento, e de que parte dela é o dinheiro. Só a classificação é gravada, e o texto do banco não é lido para isso.

| Campo | Uso |
|---|---|
| `operationType` | `RESGATE_APLIC_FINANCEIRA` vem em toda operação de aplicação, inclusive na saída e no rendimento. `RENDIMENTO_APLIC_FINANCEIRA` é o rendimento, previsto na documentação. Com outro valor ou sem ele, a operação fica não informada, seja qual for a categoria |
| `categoryId` | Na entrada de uma operação de aplicação, `03060000` (juros e dividendos) e `03010000` (investimento automático) são rendimento. Com outra categoria ou sem ela, é capital |

A saída de uma operação de aplicação é sempre capital. O limite aceito: a venda de ações creditada pela corretora pode vir na categoria dos proventos e contar como rendimento, porque nenhum campo a separa.

## O total da fatura

De cada fatura do `GET /bills`, a leitura usa o id, que liga as transações a ela, o vencimento (`dueDate`), o fechamento (`billClosingDate`) e o total cobrado (`totalAmount`). O total é esperado positivo quando a fatura cobra e negativo quando sobra crédito. Os encargos (`financeCharges`) não são somados: o encargo listado também vem como transação, e somá-lo contaria em dobro.

Em toda sincronização, depois de gravar as faturas novas, o total de cada fatura lida que esteja importada, nova ou antiga, é comparado com a soma dos lançamentos gravados dela, de todos os cartões e com os estornos, sem o pagamento da fatura anterior. A comparação é exata. Quando não fecha, a resposta da API e a da `sincronizar_open_finance` avisam o total e quanto falta ou sobra, e o log, só o vencimento e o sentido. O aviso não impede a importação, e a fatura sem `totalAmount` não é conferida. A regra está no [modelo de domínio](modelo-de-dominio.md#importação-de-um-extrato-ou-de-uma-fatura).

O aviso não afirma a causa, porque a fatura não a diz. As possíveis:

- **Falta:** a parcela de uma compra anterior ao histórico que a Pluggy guarda, que entra no total sem vir como transação; a fatura mais antiga desse histórico, que pode vir só com parte das transações; um encargo sem transação; o saldo não pago da fatura anterior, somado ao total; um lançamento que a importação já tinha gravado por outra fatura, e que conta só nela; um lançamento que a fonte só entregou depois de a fatura ser importada.
- **Sobra:** um estorno ou um crédito que entrou no total sem vir como transação.
- **Qualquer uma:** duas contas-cartão do mesmo banco com o mesmo ciclo, que contam como uma fatura só.

A sincronização não completa a fatura já importada: o lançamento que faltou não é gravado depois. Por isso, o aviso se repete em cada sincronização que lê a fatura, enquanto ela não fechar. Ele também some quando a fatura sai dos 12 meses do período padrão, porque ela deixa de ser lida, mesmo sem ter sido completada. Com um período escolhido na chamada, só as faturas lidas nele são conferidas.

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
