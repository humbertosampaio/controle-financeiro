# Ambiente local

O que preparar uma vez por máquina antes de subir o AppHost (`dotnet run --project src/ControleFinanceiro.AppHost`), que sobe o Postgres, o Seq, a API e o worker.

1. **Aspire CLI** na mesma versão do `Aspire.Hosting.AppHost` do `Directory.Packages.props`. Ela dá o `aspire describe` e o `aspire logs`, que leem o estado e os logs dos recursos sem o navegador.

   ```powershell
   dotnet tool install -g Aspire.Cli --version <versão>
   ```

   Ao atualizar o Aspire, atualize a CLI junto: `dotnet tool update -g Aspire.Cli --version <versão>`.

2. **Senha do Postgres** nos User Secrets do AppHost, nunca em `appsettings*.json` (inviolável 2 do `CLAUDE.md` da raiz):

   ```powershell
   dotnet user-secrets set "Parameters:PostgresPassword" "<senha>" --project src/ControleFinanceiro.AppHost
   ```

3. **Senha de admin do Seq** nos User Secrets do AppHost. Escolha uma senha nova: ela vira a do usuário `admin` na primeira subida e depois fica no volume `seq-volume` (a configuração do Seq está em [docs/servidor-mcp.md](../docs/servidor-mcp.md#seq)):

   ```powershell
   dotnet user-secrets set "Parameters:SeqAdminPassword" "<senha>" --project src/ControleFinanceiro.AppHost
   ```

4. **Chave de ingestão do Seq** nos User Secrets da API e do worker, a mesma chave do servidor MCP e do agente (como criá-la está em [docs/servidor-mcp.md](../docs/servidor-mcp.md#seq)):

   ```powershell
   dotnet user-secrets set "Seq:ApiKey" "<chave>" --project src/ControleFinanceiro.WebApi
   dotnet user-secrets set "Seq:ApiKey" "<chave>" --project src/ControleFinanceiro.Worker
   ```

5. **Credenciais e itens da Pluggy** nos User Secrets da API, do worker e do servidor MCP, que sincronizam pelo Open Finance. Sem eles, nenhum dos três sobe: a seção `Pluggy` é conferida na partida. O `ClientId` e o `ClientSecret` vêm do Dashboard da Pluggy, e cada `Itens:<n>` é o itemId de uma conexão do MeuPluggy, a partir de `0`:

   ```powershell
   dotnet user-secrets set "Pluggy:ClientId" "<client-id>" --project src/ControleFinanceiro.WebApi
   dotnet user-secrets set "Pluggy:ClientSecret" "<client-secret>" --project src/ControleFinanceiro.WebApi
   dotnet user-secrets set "Pluggy:Itens:0" "<item-id>" --project src/ControleFinanceiro.WebApi
   ```

   Depois, copie para o worker todos os da API:

   ```powershell
   dotnet user-secrets list --project src/ControleFinanceiro.WebApi | Select-String '^Pluggy:' | ForEach-Object { $chave, $valor = $_.Line -split ' = ', 2; dotnet user-secrets set $chave $valor --project src/ControleFinanceiro.Worker }
   ```

   E para o servidor MCP, como nos [pré-requisitos dele](../docs/servidor-mcp.md#pré-requisitos).

   Ao renovar uma autorização no MeuPluggy, o itemId da conexão muda: atualize o `Itens:<n>` na API, no worker e no servidor MCP, e reinicie os três. O host que ficar com o item antigo recebe a conexão expirada.

6. **Usuário da sincronização diária** nos User Secrets do worker, o mesmo `Mcp:IdUsuario` do servidor MCP. Sem ele, o worker não sobe: a seção `SincronizacaoDiaria` é conferida na partida. O worker sincroniza na subida e depois a cada 24 h:

   ```powershell
   $idUsuario = (dotnet user-secrets list --project src/ControleFinanceiro.Mcp | Select-String '^Mcp:IdUsuario = (.+)$').Matches[0].Groups[1].Value
   dotnet user-secrets set "SincronizacaoDiaria:IdUsuario" $idUsuario --project src/ControleFinanceiro.Worker
   ```

## Recomeçar do zero

Para apagar o que o Open Finance traz e sincronizar de novo. O [`limpar-open-finance.sql`](limpar-open-finance.sql) apaga as contas, as importações, as transações, as transferências próprias entre elas, inclusive as desfeitas, as marcas de devolução de aporte, os pagamentos de fatura, todas as despesas, com os vínculos e as cobranças delas, e as mensagens do outbox. Ficam o usuário e os descontos salariais, os cartões, os beneficiários, as categorias e as empresas com os aliases e as despesas recorrentes, cujas despesas do mês voltam a ser só previstas. A sincronização acha os cartões cadastrados pelo final e só cria os que faltam. Os comandos rodam da raiz do repositório.

1. **Backup do banco** em `dados/`, com o AppHost rodando (o container do Postgres se chama `database`):

   ```powershell
   $arquivo = "controlefinanceiro-$(Get-Date -Format yyyy-MM-dd-HHmm).dump"
   docker exec database sh -c "PGPASSWORD=`$POSTGRES_PASSWORD pg_dump -U postgres -Fc -f /tmp/$arquivo controlefinanceiro"
   docker cp "database:/tmp/$arquivo" "dados/$arquivo"
   ```

2. **Limpeza**, numa transação só, que confere no fim que nada do Open Finance ficou para trás; um erro desfaz tudo:

   ```powershell
   docker cp desenvolvimento-local/limpar-open-finance.sql database:/tmp/limpar-open-finance.sql
   docker exec database sh -c "PGPASSWORD=`$POSTGRES_PASSWORD psql -U postgres -d controlefinanceiro -v ON_ERROR_STOP=1 -f /tmp/limpar-open-finance.sql"
   ```

   O `pg_dump` e o `psql` rodam pelo `sh` do container, que lê a senha do `POSTGRES_PASSWORD` dele: sem ela, o `pg_dump` cria o arquivo vazio e falha. A crase deixa o PowerShell passar a variável sem expandi-la, e o comando não leva aspas internas, que o PowerShell perde ao repassar os argumentos ao `docker`.

3. **Sincronização**, com os User Secrets da Pluggy preenchidos (passo 5 da preparação, um `Itens:<n>` por conexão). Antes de rodar, confira o mês de início e o valor de cada recorrente no crédito e corrija o que estiver errado pelo `PATCH /api/despesas-recorrentes/{id}`: o worker liga as compras a partir do início, e só as que estão dentro da margem em torno do valor. O `POST` sem período precisa do corpo `{}`: sem ele, a API responde 415. O id do usuário vai no header `Id-Usuario` de toda chamada, e é o `Mcp:IdUsuario` dos User Secrets do servidor MCP:

   ```powershell
   $cabecalho = @{ 'Id-Usuario' = (dotnet user-secrets list --project src/ControleFinanceiro.Mcp | Select-String '^Mcp:IdUsuario = (.+)$').Matches[0].Groups[1].Value }
   Invoke-RestMethod -Method Post -Uri 'https://localhost:7029/api/sincronizacoes' -Headers $cabecalho -ContentType 'application/json' -Body '{}' | ConvertTo-Json -Depth 10
   ```

   A resposta traz cada conexão com as contas e os cartões. Cada conta vem com o tipo informado pela Pluggy, as transações lidas, novas e já existentes, ou a recusa da conta. Cada cartão vem com as faturas fechadas dos últimos 12 meses ainda não importadas, cada uma gravada num commit próprio, com os cartões da fatura (obtidos ou criados pelo final, com o papel da fonte e o ciclo estimado pelas faturas) e as despesas adiadas e parceladas criadas, ou a recusa da fatura; ou a recusa do cartão inteiro. Uma segunda sincronização relê só os últimos dias de cada conta e pula as faturas já importadas. Para trazer o que a Pluggy guarda de antes dos 12 meses, mande no corpo um período mais antigo, com o mesmo `$cabecalho`:

   ```powershell
   Invoke-RestMethod -Method Post -Uri 'https://localhost:7029/api/sincronizacoes' -Headers $cabecalho -ContentType 'application/json' -Body (@{ inicio = '2020-01-01'; fim = (Get-Date -Format 'yyyy-MM-dd') } | ConvertTo-Json) | ConvertTo-Json -Depth 10
   ```

   Cada sincronização consulta o `/bills` da Pluggy uma vez por cartão com fatura fechada no período. O que cada chamada consome das cotas e os sinais de cota esgotada estão no [docs/pluggy.md](../docs/pluggy.md#na-prática).

4. **Conferência dos cartões**: os finais dos `Cartoes` de cada fatura gravada, ou a `listar_cartoes` do servidor MCP, com banco, final e dias, devem ser os dos cartões que você tem. Um final que você não reconhece, ou um cartão com o banco ou os dias errados, se resolve restaurando o backup do passo 1 e corrigindo a causa (o cadastro do cartão ou o código) antes de sincronizar de novo. A restauração usa o backup mais recente de `dados/` e roda numa transação só, que espera as transações abertas da API e do worker:

   ```powershell
   $arquivo = (Get-ChildItem dados/controlefinanceiro-*.dump | Sort-Object LastWriteTime | Select-Object -Last 1).Name
   docker cp "dados/$arquivo" "database:/tmp/$arquivo"
   docker exec database sh -c "PGPASSWORD=`$POSTGRES_PASSWORD pg_restore -U postgres -d controlefinanceiro --clean --if-exists --single-transaction /tmp/$arquivo"
   ```

5. **Worker** de pé (o AppHost o sobe), para tratar as mensagens do outbox que a sincronização deixou, entre elas a conciliação das parcelas e dos estornos das faturas, a ligação das compras às recorrentes e a identificação das transferências próprias. Espere todas serem tratadas antes de seguir: até lá, a compra da recorrente aparece como avulsa. O comando mostra quantas faltam, e chega a 0; se parar antes, alguma falhou, e o motivo está na coluna `ultimo_erro` dela:

   ```powershell
   docker exec database sh -c "PGPASSWORD=`$POSTGRES_PASSWORD psql -U postgres -d controlefinanceiro -At -c 'SELECT count(*) FROM mensagens_outbox WHERE processada_em IS NULL'"
   ```

   A ligação só alcança as recorrentes vigentes no mês da fatura, e só as compras dentro da margem em torno do valor delas. Se o início de alguma ainda estiver tarde demais, antecipe-o, e se o valor estiver errado, corrija-o, pelo mesmo `PATCH` do passo 3: o worker liga as compras que passam a servir. O início cedo demais já não se adia assim: a compra ligada num mês anterior ao novo início faz o `PATCH` responder 409. Desfaça antes a ligação de cada uma, pelo `DELETE /api/despesas/{idDespesa}/recorrente`, sabendo que a compra desfeita não é ligada de novo sozinha a nenhuma recorrente: para ligá-la, confirme-a pelo `POST` da mesma rota, com o `idDespesaRecorrente` no corpo. A ligação que você tinha desfeito se perde com a limpeza, e o worker a refaz: desfaça-a outra vez.

6. **Compras em dúvida** das recorrentes no crédito: as que podem ser de uma recorrente, mas que o worker não ligou sozinho, porque mais de uma serve, a mesma serve a duas ou o valor está fora da margem. O comando consulta cada recorrente e abre uma janela com as candidatas, mês a mês desde o início dela. Selecione as que são da recorrente (Ctrl para mais de uma) e confirme no OK; o Cancelar não liga nenhuma. A confirmação que a API recusar aparece no fim com o motivo, como a segunda compra da mesma recorrente no mês. Rodar de novo mostra as que você não confirmou, menos as do mês em que a recorrente já ganhou a despesa dela. Uma delas pode deixar de ter dúvida depois de uma confirmação, e aí o worker a liga sozinho no próximo evento que reavaliar as ligações, como uma fatura nova: se ela não for da recorrente, desfaça a ligação pelo `DELETE` do passo 5.

   A janela mostra a descrição das compras sem mascarar os documentos: quem roda o comando é você, e não uma sessão do Claude.

   ```powershell
   $cabecalho = @{ 'Id-Usuario' = (dotnet user-secrets list --project src/ControleFinanceiro.Mcp | Select-String '^Mcp:IdUsuario = (.+)$').Matches[0].Groups[1].Value }
   $api = 'https://localhost:7029/api'
   $candidatas = foreach ($recorrente in (Invoke-RestMethod "$api/despesas-recorrentes" -Headers $cabecalho).despesasRecorrentes) {
       foreach ($mes in (Invoke-RestMethod "$api/despesas-recorrentes/$($recorrente.id)/compras-candidatas" -Headers $cabecalho).meses) {
           foreach ($compra in $mes.compras) {
               [pscustomobject]@{
                   Mes = '{0}-{1:00}' -f $mes.ano, $mes.mes
                   Recorrente = $recorrente.descricao
                   ValorRecorrente = $recorrente.valor
                   Compra = $compra.descricao
                   Data = $compra.data
                   Valor = $compra.valor
                   DentroMargem = $compra.estaDentroMargem
                   IdDespesa = $compra.idDespesa
                   IdRecorrente = $recorrente.id
               }
           }
       }
   }
   $candidatas | Out-GridView -Title 'Selecione as compras que são da recorrente' -PassThru | ForEach-Object {
       $escolhida = $_
       try {
           $corpo = @{ idDespesaRecorrente = $escolhida.IdRecorrente } | ConvertTo-Json
           Invoke-RestMethod -Method Post -Uri "$api/despesas/$($escolhida.IdDespesa)/recorrente" -Headers $cabecalho -ContentType 'application/json' -Body $corpo | Out-Null
       }
       catch {
           $motivo = if ($_.ErrorDetails.Message) { ($_.ErrorDetails.Message | ConvertFrom-Json).errors.reason } else { $_.Exception.Message }
           [pscustomobject]@{ Mes = $escolhida.Mes; Recorrente = $escolhida.Recorrente; Data = $escolhida.Data; Valor = $escolhida.Valor; Recusa = $motivo }
       }
   }
   ```

   O mês em que a recorrente já tem despesa gravada não aparece, nem a compra que teve a ligação desfeita.

7. **Roteiro de conferência** do [servidor MCP](../docs/servidor-mcp.md#roteiro-de-conferência), de ponta a ponta, inclusive os candidatos a pagamento da fatura sincronizada.

O gabarito da [avaliação do agente](../docs/agente-conciliacao.md#avaliar-a-taxa-de-acerto) são os vínculos confirmados, que a limpeza apaga: refaça os vínculos das despesas previstas das recorrentes antes de avaliar de novo.

## Log da API e do worker

A API e o worker logam pelo Serilog, configurado na seção `Serilog` do `appsettings.json` de cada um, em três lugares:

- **no console**, que o dashboard do Aspire mostra em Console;
- **no dashboard do Aspire**, em Structured Logs, ligado aos traces pelo `TraceId` e pelo `SpanId`. O endereço, o protocolo, a chave e o nome do recurso vêm das variáveis `OTEL_*` que o AppHost injeta; rodando fora dele, esse destino não existe. Traces e métricas ficam no OpenTelemetry ([abaixo](#traces-e-métricas-da-api-e-do-worker));
- **no Seq local**, com o `service.name` `webapi` e `worker`, do mesmo jeito que o do [servidor MCP](../docs/servidor-mcp.md#seq): `Information` ou mais grave, com a exceção inteira, e o endpoint no `appsettings.Development.json`.

O pedido que a API recusa por uma regra do negócio (um 404, um 409 ou um 422 vindo de um `Erro`) deixa um `Warning` com o `Codigo` e a `Descricao`, que diz o motivo e pode citar o banco, o final de uma conta ou de um cartão e o tipo da conta. A validação de entrada (400) não deixa nada, porque a mensagem pode repetir o que foi digitado, nem o recurso inexistente: o 404 dele e o 422 da despesa recorrente cujo beneficiário, categoria ou cartão não é do usuário.

A sincronização, pela API ou pelo worker, deixa os avisos, as recusas e o período recusado em `Warning`, as contagens em `Information` e a falha ao listar as conexões em `Error`, com os mesmos dados do [log do servidor MCP](../docs/servidor-mcp.md#log-do-servidor).

Os testes de integração tiram da API em memória os endpoints de log, de traces e de métricas do Seq e conferem que ficaram vazios: o log, os traces e as métricas deles não chegam ao Seq do desenvolvedor.

## Traces e métricas da API e do worker

O OpenTelemetry do `ServiceDefaults` manda os traces e as métricas (ASP.NET Core, HttpClient e runtime) a dois destinos, cada um com o seu exportador:

- **ao dashboard do Aspire**, pelas variáveis `OTEL_*` que o AppHost injeta;
- **ao Seq local**, pelos endpoints `OpenTelemetry:Traces:Seq:Endpoint` e `OpenTelemetry:Metrics:Seq:Endpoint` do `appsettings.Development.json` e a chave `Seq:ApiKey` dos User Secrets, a mesma do log. As variáveis `OTEL_*` não valem para ele, e sem o endpoint de um sinal o exportador dele não é registrado. Com o Seq fora do ar, o lote é descartado, e a API e o worker respondem como antes. No Seq, o `TraceId` de um log leva ao trace dele.

As métricas vão ao Seq em temporalidade delta, a que ele recomenda, e só as versões a partir da 2026.1 as aceitam por OTLP. Elas levam nomes de instrumento, rota, método, status e dados do runtime, nenhum dado financeiro.

O que cada span leva:

- **requisição da API:** método, rota, `url.path` (com os ids da rota), status e duração. A query string chega redigida (`?filtro=Redacted`), e o corpo, os headers e a exceção não vão;
- **consulta da API ao banco** (`AddConsultasBanco` da Persistence, pelo `Npgsql.OpenTelemetry`, registrado só na API), filha da requisição que a fez: o SQL parametrizado (tabelas, colunas e `$1`, `$2`), o banco, o host e o usuário do Postgres, nunca os valores dos parâmetros. Na falha do comando, o Npgsql grava no span a exceção, com a mensagem e a pilha, e a mensagem do Postgres pode repetir um valor; é o mesmo risco aceito do log de erro do EF, que já vai ao Seq, e as opções de rastreio do Npgsql não permitem desligá-lo. O worker não registra essa fonte: a consulta ao outbox a cada volta do laço viraria um trace raiz;
- **chamada da API à Pluggy** (instrumentação de `HttpClient` do ServiceDefaults), filha da requisição que a fez: método, host, caminho (com o itemId da conexão), status e duração. A query chega redigida, e o corpo e os headers, com o token da Pluggy, não vão. O log `System.Net.Http.HttpClient` da API registra a mesma URL. No worker, a chamada da sincronização diária aparece como trace raiz, sem requisição acima dela;
- **mensagem do outbox no worker** (`ControleFinanceiro.Outbox`, span `ProcessarMensagem`), aberto só quando há mensagem pendente: o `IdMensagem` e o `TipoEvento`, e, na falha, o status de erro com o tipo da exceção. O `Conteudo` da mensagem nunca vai, porque traz dados das transações importadas.

O servidor MCP e o agente de conciliação não sobem pelo AppHost: os pré-requisitos deles estão no [docs/servidor-mcp.md](../docs/servidor-mcp.md) e no [docs/agente-conciliacao.md](../docs/agente-conciliacao.md).
