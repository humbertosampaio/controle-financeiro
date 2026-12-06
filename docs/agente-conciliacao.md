# Agente de conciliação

Como rodar o agente de conciliação (`src/ControleFinanceiro.Agente`, com o host de linha de comando `src/ControleFinanceiro.Agente.Cli`) e ler a saída dele. Para cada saída de um mês ainda sem vínculo, o agente sugere a despesa pendente mais provável, com um nível de confiança, os critérios e o motivo. **Nada é gravado**: as sugestões saem no stdout.

## Como funciona

O agente é um cliente MCP do servidor publicado: sobe o processo do servidor por stdio e recebe os dados só pelas ferramentas dele, que já entregam a projeção mínima e a máscara dos documentos. Ao modelo, pela Claude API, são oferecidas só:

- as listagens `listar_transacoes_sem_vinculo` e `listar_despesas_pendentes`, sempre com o ano e o mês da conciliação;
- as ferramentas locais `registrar_sugestao` e `registrar_sem_sugestao`, com que o modelo registra a decisão de cada transação.

A ferramenta local aceita só transações e despesas das listagens da conversa, uma despesa por transação e cada despesa para uma transação só, e confere o par na `prever_vinculo` do servidor, cujo resultado não vai ao modelo. O modelo recebe só se o registro foi aceito e, na recusa, o motivo (um código fixo). A conversa termina quando o modelo responde sem chamar ferramenta, ou falha ao passar do `Agente:MaximoIteracoes`.

## Pré-requisitos

1. **Servidor MCP pronto**: Postgres de pé, User Secrets do servidor (conexão e `Mcp:IdUsuario`) e o servidor publicado em `artifacts/mcp/`, como no [docs/servidor-mcp.md](servidor-mcp.md#pré-requisitos). O agente usa os dados do usuário do servidor.
2. **Despesas do mês geradas**: o agente casa as saídas com as despesas pendentes, que nascem das despesas fixas pelo `POST /api/usuarios/{idUsuario}/despesas/geracoes`. Sem elas, toda transação sai sem sugestão.
3. **Chave da Claude API nos User Secrets do host**, criada no Console em API keys ("Use an API key"). O login do `ant auth login` não serve: o host exige a chave.

   ```bash
   dotnet user-secrets set "Anthropic:ApiKey" "<chave>" --project src/ControleFinanceiro.Agente.Cli
   ```

## Como rodar

A partir da raiz do repositório, de onde parte o `Agente:Servidor:CaminhoDll` do `appsettings.Development.json`:

```bash
dotnet run --project src/ControleFinanceiro.Agente.Cli -- <ano> <mes>
```

As opções são validadas na partida: sem a `ApiKey`, sem o `Modelo`, com limites que não sejam positivos, sem a DLL do servidor ou com a `Url` preenchida (o transporte HTTP ainda não é suportado), o host não sobe e escreve no stderr a chave da configuração e o problema, sem o valor. O modelo e os limites ficam no `appsettings.json` do host (`Agente:Modelo`, `Agente:MaximoIteracoes`, `Agente:MaximoTokens`).

## Saída

O stdout é JSON Lines: uma linha por sugestão aceita, assim que o modelo a registra, e o relato na última. O log (Serilog) vai ao stderr, a `logs/agente-.log`, na pasta do host, e ao Seq local, com o `service.name` `agente`, do mesmo jeito que o do [servidor MCP](servidor-mcp.md#seq). O servidor que o agente sobe manda o próprio log com o `service.name` `mcp`. A chave de ingestão vai nos User Secrets do host:

```powershell
dotnet user-secrets set "Serilog:WriteTo:Seq:Args:apiKey" "<chave>" --project src/ControleFinanceiro.Agente.Cli
```

```json
{"tipo":"sugestao","idTransacao":"…","idDespesa":"…","confianca":"Media","criterios":["Beneficiario","AliasExtrato","Data"],"motivo":"…"}
{"tipo":"relato","aceitas":1,"semSugestao":[{"idTransacao":"…","motivo":"…"}],"naoAvaliadas":[],"tokensEntrada":14180,"tokensSaida":3539}
```

- `confianca`: `Baixa`, `Media` ou `Alta`; `criterios`: `Beneficiario`, `AliasExtrato`, `Valor` e `Data`.
- `naoAvaliadas`: transações listadas que o modelo não tratou. Vazio é o esperado.
- Código de saída: `0` com o relato, `1` com configuração inválida ou conversa que não terminou (as sugestões já escritas ficam), `2` com argumentos errados.

## O que vai à Claude API

O prompt de sistema fixo, o ano e o mês, os resultados das duas listagens (os tipos de saída do servidor: da transação, id, data, valor, descrição e contraparte mascaradas; da despesa pendente, os campos da despesa e o nome e os aliases do beneficiário) e a resposta das ferramentas locais. Não vão o resultado da `prever_vinculo`, a sugestão, mensagem de exceção, conta, agência, saldo, categoria nem forma de pagamento. As regras estão em [`src/ControleFinanceiro.Agente/CLAUDE.md`](../src/ControleFinanceiro.Agente/CLAUDE.md) e são conferidas pelo `AgenteArquiteturaTests` e pelo `SaidaModeloArquiteturaTests`.

O motivo da sugestão é texto do modelo e pode citar o que ele leu (o nome do beneficiário, o valor): ele sai só no stdout local, nunca volta à API, e a saída do agente sobre dados reais não entra em issue, PR nem commit.
