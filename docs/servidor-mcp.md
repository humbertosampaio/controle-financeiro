# Servidor MCP

Como registrar o servidor MCP (`src/ControleFinanceiro.Mcp`) no Claude Code e no Claude Desktop e conferir que ele responde. O servidor roda por stdio: não abre porta nem sobe pelo AppHost, quem o inicia é o cliente MCP.

## Pré-requisitos

1. **Postgres de pé**, pelo AppHost:

   ```powershell
   dotnet run --project src/ControleFinanceiro.AppHost
   ```

2. **User Secrets do servidor**: a conexão e o usuário cujos dados as ferramentas leem. O servidor os carrega mesmo fora de Development.

   ```powershell
   dotnet user-secrets set "ConnectionStrings:controlefinanceiro" "<conexão>" --project src/ControleFinanceiro.Mcp
   dotnet user-secrets set "Mcp:IdUsuario" "<id do usuário>" --project src/ControleFinanceiro.Mcp
   ```

   Variável de ambiente vence o secret, mas a conexão com senha fica só no User Secret, nunca no `env` de um `.mcp.json` ou do `claude_desktop_config.json`. O guardrail e o `pre-commit` barram senha no `.mcp.json`. Sem o `Mcp:IdUsuario`, só o `verificar_servidor` e a `verificar_processamento` respondem.

   O servidor também sincroniza pelo Open Finance e precisa da seção `Pluggy`, a mesma da API ([passo 5 do ambiente local](../desenvolvimento-local/ambiente-local.md)). Copie para ele todos os secrets `Pluggy:` da API:

   ```powershell
   dotnet user-secrets list --project src/ControleFinanceiro.WebApi | Select-String '^Pluggy:' | ForEach-Object { $chave, $valor = $_.Line -split ' = ', 2; dotnet user-secrets set $chave $valor --project src/ControleFinanceiro.Mcp }
   ```

   Sem a seção `Pluggy`, o servidor não sobe, e o motivo sai no stderr.

3. **Servidor publicado** em `artifacts/mcp/` (ignorada pelo git):

   ```powershell
   pwsh scripts/PublicarMcp.ps1
   ```

   O cliente executa essa cópia, e não a saída de `bin/`: no Windows o processo do servidor trava a DLL carregada, e um `dotnet build` com uma sessão aberta falharia. O `dotnet run` também não serve, porque escreve a saída do build no stdout, que é do protocolo. Depois de mudar o servidor, publique de novo e reconecte. Com uma sessão usando o servidor, a publicação falha por arquivo travado: feche a sessão antes, ou publique com `pwsh scripts/PublicarMcp.ps1 -EncerrarServidores`, que encerra só os processos que executam esta cópia publicada e lista os PIDs encerrados. As sessões continuam abertas e voltam a ter as ferramentas ao reconectar (`/mcp` no Claude Code; no Claude Desktop, reinicie o app pela bandeja). Uma chamada de ferramenta em andamento é interrompida.

## Claude Code

O servidor está registrado no projeto, em [`.mcp.json`](../.mcp.json), com o nome `controle-financeiro` e caminho relativo à raiz do repositório. Vale para o `claude` no terminal e para a aba Code do app Claude, desde que a sessão seja aberta na raiz do repositório.

1. Na primeira sessão, o Claude Code pergunta se aprova os servidores do `.mcp.json` do projeto. Aprove o `controle-financeiro`.
2. Um registro antigo de escopo local com o mesmo nome vence o do projeto e o esconde. Confira com `claude mcp get controle-financeiro`: o escopo tem de ser `Project config`. Se aparecer `Local config`, remova o registro local:

   ```powershell
   claude mcp remove controle-financeiro -s local
   ```

3. `/mcp` lista o servidor como conectado e reconecta depois de uma nova publicação.

O stderr do servidor fica em `%LOCALAPPDATA%/claude-cli-nodejs/Cache/<projeto>/mcp-logs-controle-financeiro/`, em que `<projeto>` é o caminho do repositório com os separadores trocados por hífen (ex.: `D--Git-controle-financeiro`). O Claude Code só o grava quando o processo cai ou reinicia: a exceção de uma ferramenta fica no [log do servidor](#log-do-servidor).

## Claude Desktop

O Claude Desktop (a aba de Chat do app; a aba Code é o Claude Code da seção anterior) não lê o `.mcp.json` do projeto. Registre o servidor no `claude_desktop_config.json` dele, que fica fora do repositório porque traz o caminho absoluto da máquina. Abra o arquivo pelo próprio app, em **Configurações → Desenvolvedor → Editar configuração**: o caminho muda conforme a instalação, e um arquivo no lugar errado é ignorado sem aviso.

| Instalação no Windows | Configuração | Logs |
|---|---|---|
| pela Microsoft Store (MSIX) | `%LOCALAPPDATA%\Claude-Data\<pasta do pacote>\claude_desktop_config.json`, ao lado das `preferences` do app | `%LOCALAPPDATA%\Claude\logs\` |
| pelo instalador comum | `%APPDATA%\Claude\claude_desktop_config.json` | `%APPDATA%\Claude\logs\` |

Na instalação MSIX, um `%APPDATA%\Claude\claude_desktop_config.json` pode existir e não ser lido. Sem o servidor registrado, o chat não tem a ferramenta e pode tentar rodar o comando no próprio ambiente de execução, que não enxerga a máquina.

Acrescente o servidor em `mcpServers`, com o caminho absoluto da DLL publicada e sem `env` de conexão. Escreva o caminho com barras comuns (`D:/...`): no JSON, a contrabarra precisa ser dobrada, e uma simples some ou quebra o arquivo.

```json
{
  "mcpServers": {
    "controle-financeiro": {
      "command": "dotnet",
      "args": ["<raiz do repositório>/artifacts/mcp/ControleFinanceiro.Mcp.dll"]
    }
  }
}
```

Feche o Claude Desktop pela bandeja (fechar a janela não encerra o app) e abra de novo. O servidor aparece no menu de ferramentas da conversa. O stderr do servidor vai para o `mcp-server-controle-financeiro.log`, na pasta de logs da tabela, e o servidor também grava o [log dele](#log-do-servidor).

O Claude Desktop pede permissão a cada chamada de ferramenta, mostra os argumentos e permite aprovar só aquela chamada. Ele não lê a meta nem o `.claude/settings.json` do projeto e oferece "permitir sempre": **nunca dê "permitir sempre" à `confirmar_vinculo`, à `confirmar_pagamento_fatura`, à `sincronizar_open_finance` nem à `vincular_automaticamente`**, se ela aparecer, ou o vínculo e o pagamento passam a ser gravados sem você ler o resumo, e a sincronização, sem você pedir. O risco é aceito por ser uma ferramenta de uso pessoal.

## Log do servidor

O servidor grava o próprio log com o Serilog, configurado pelo [`appsettings.json`](../src/ControleFinanceiro.Mcp/appsettings.json) do projeto e pelo [`appsettings.Development.json`](../src/ControleFinanceiro.Mcp/appsettings.Development.json), que ele carrega sempre, em três lugares:

- **no arquivo** `artifacts/mcp/logs/mcp-AAAAMMDD.log`, ao lado da DLL publicada, seja qual for o diretório de trabalho do cliente. Ele vira um arquivo novo a cada dia e a cada 10 MB, e só os 14 mais recentes ficam. O Claude Code e o Claude Desktop podem subir a mesma cópia ao mesmo tempo e dividem o arquivo: as linhas "Application started" e "Application is shutting down" separam os processos;
- **no stderr**, que vai para o log do cliente (seções acima). O stdout é do protocolo e não recebe log;
- **no Seq local**, por OTLP, com o `service.name` `mcp` e o `IdProcesso` de cada processo, para separar o Claude Code, o Claude Desktop e o agente quando estão no ar ao mesmo tempo. Veja [Seq](#seq) abaixo.

Fica registrado o que for `Warning` ou mais grave, além do início e da parada do processo. A exceção de uma ferramenta aparece em `Error`, com o tipo e a pilha, enquanto o modelo recebe só "An error occurred invoking '<ferramenta>'.". Uma falha na partida, como a connection string ausente, aparece em `Fatal`.

As recusas também ficam em `Warning`: na `sincronizar_open_finance`, cada aviso, com o banco, a origem (conexão, conta ou cartão) e a descrição, cada conta, cartão ou fatura recusada, que leva também o código, e o período que termina depois de hoje, com o código e a descrição; no `confirmar_vinculo` e no `confirmar_pagamento_fatura`, a mensagem que o modelo recebeu; na `vincular_automaticamente`, a mensagem devolvida ao agente. Na recusa do aporte, essa mensagem leva a razão social da empresa, com os documentos mascarados. A descrição pode citar o banco, o final da conta ou do cartão e o tipo da conta. O aviso da fatura que não fecha com o total cobrado leva ao log só o vencimento e se os lançamentos somam mais ou menos que o total, sem nenhum valor, e se repete em cada sincronização que lê a fatura, enquanto ela não fechar. A falha ao listar as conexões fica em `Error`. Não vão ao log a prévia recusada nem a sincronização recusada antes de começar, por um período mal informado (incompleto, com data inválida ou invertido) ou pelo usuário configurado que não existe: o motivo volta só ao modelo.

Para ver mais detalhes, suba o nível por variável de ambiente, só durante a investigação, e nunca no `appsettings.json` versionado. Por exemplo, num terminal na raiz do repositório:

```powershell
$env:Serilog__MinimumLevel__Override__ModelContextProtocol = 'Debug'; claude
```

A variável continua no terminal depois que o `claude` fecha: remova-a com `Remove-Item Env:Serilog__MinimumLevel__Override__ModelContextProtocol` ou feche o terminal.

Em `Debug` ou `Verbose` (o Serilog não tem `Trace`), o SDK pode registrar as mensagens JSON-RPC inteiras, com os argumentos e as respostas das ferramentas, ou seja, as transações que o modelo viu. Elas vão para o arquivo e para o stderr que o cliente guarda. Ao terminar a investigação, remova a variável e apague os arquivos de `artifacts/mcp/logs/` gravados durante ela.

O arquivo pode trazer dados de uma transação na mensagem de uma exceção e a razão social de uma empresa sua na recusa do aporte, além do host e do nome do banco. Ele fica só na máquina: o `.gitignore` o ignora, o `pre-commit` barra um `*.log` ou uma pasta `logs/` no stage, e nenhuma ferramenta o lê. Pode ser apagado à vontade.

### Seq

O Seq junta num lugar só, com busca pelas propriedades, o log do servidor MCP e do [agente](agente-conciliacao.md#saída), que não aparecem no dashboard do Aspire, e o da [API e do worker](../desenvolvimento-local/ambiente-local.md#log-da-api-e-do-worker), além dos [traces deles](../desenvolvimento-local/ambiente-local.md#traces-e-métricas-da-api-e-do-worker).

- **Subir:** o AppHost (`dotnet run --project src/ControleFinanceiro.AppHost`) sobe o container `seq`, persistente como o Postgres: ele continua no ar com o AppHost parado, e os dados ficam no volume `seq-volume`. Com o Seq fora do ar, o servidor roda e encerra como antes, e o arquivo continua sendo gravado.
- **Onde ver:** http://localhost:5341, presa em `127.0.0.1`, com o usuário `admin`. Filtre pelo `service.name` e separe os processos pelo `IdProcesso`.
- **Senha de admin:** escolhida por você e gravada nos User Secrets do AppHost (`Parameters:SeqAdminPassword`, em [ambiente local](../desenvolvimento-local/ambiente-local.md)). Ela só vale na primeira subida: depois fica no volume, e a troca é pela interface do Seq.
- **Chave de ingestão:** o login da interface não protege a ingestão. Uma vez, ligue em Settings → API Keys a exigência de chave na ingestão, para o Seq recusar evento sem chave, e crie uma chave só de ingestão. Grave-a nos User Secrets do servidor, do agente, da API e do worker, nunca em `appsettings*.json` (o `pre-commit` barra):

  ```powershell
  dotnet user-secrets set "Seq:ApiKey" "<chave>" --project src/ControleFinanceiro.Mcp
  ```

  Sem a chave, o Seq recusa cada lote e nada avisa: o processo roda normalmente, e só o Seq fica vazio. Se ele estiver vazio, confira a chave antes de tudo.

- **Retenção:** 14 dias, a mesma do arquivo, numa política de retenção criada pela interface do Seq.
- **O que vai ao Seq:** os eventos `Information` ou mais graves, com o template, as propriedades e a exceção inteira, como no arquivo: a mensagem de uma exceção pode citar dados de uma transação, e a recusa do aporte, a razão social de uma empresa sua. Nada abaixo de `Information` sai para ele, mesmo com o nível subido por variável: o JSON-RPC do `Debug` fica só no arquivo e no stderr. O endpoint fica no `appsettings.Development.json`, com `127.0.0.1`, e não `localhost`: o .NET tentaria antes o `::1`, onde o Seq não escuta, e cada processo levaria uns 2 s a mais. As variáveis `OTEL_*` do ambiente não o mudam.

## Vínculo em duas etapas

O vínculo de uma saída a uma despesa é gravado em duas chamadas, e só a segunda grava:

1. **`prever_vinculo`** recebe os ids da transação e da despesa e o mês e o ano da despesa, aplica a regra do vínculo em memória e devolve a transação, a despesa, o valor previsto e um `resumo` em linhas, com os documentos mascarados e sem ids. O modelo o mostra num bloco de código, porque fora dele o markdown do chat junta as linhas. Nada é gravado, e o cliente não pergunta nada.
2. **`confirmar_vinculo`** recebe o `resumo` da prévia, com as mesmas quebras de linha, e os mesmos ids, mês e ano. O cliente pede a sua aprovação antes de chamá-la, e o pedido mostra os argumentos, com o resumo primeiro: é o texto que você aprova, e não dois GUIDs. O servidor refaz o vínculo do zero e só grava se o resumo recalculado for o mesmo.

O resumo traz um dado por linha, com a transação e a despesa em blocos separados por uma linha vazia (valores fictícios):

```text
Saída
Valor: R$ 105,30
Data: 15/04/2026
Descrição: Pagamento com Pix EMPRESA EXEMPLO
Contraparte: EMPRESA EXEMPLO LTDA

Despesa
Valor previsto: R$ 100,00
Mês de referência: 04/2026
Descrição: Despesa exemplo

Atenção: este vínculo já tinha sido desfeito e está sendo refeito.
```

- **O primeiro bloco** começa por `Saída`, na transação da conta, ou por `Compra`, na do cartão. A linha `Contraparte` só aparece quando o banco a informa, e a descrição sem letra nem dígito sai como `(sem descrição)`.
- **Os avisos** formam o último bloco, um por linha: a compra estornada, as parcelas canceladas e o vínculo refeito, nessa ordem. Sem aviso, o bloco não existe.
- **O texto livre ocupa só a própria linha.** Na descrição e na contraparte, a quebra de linha vira um espaço e o caractere de formatação invisível sai, para um texto do banco não simular outro campo.
- **A conferência** tolera só a troca do tipo da quebra de linha (CRLF, LF ou CR), a troca de um espaço por outro e os espaços ou quebras nas pontas do texto. Juntar as linhas ou tirar a linha vazia já é outro resumo, e devolve `ResumoDivergente`.

A despesa é procurada só entre as do mês informado, gravadas ou previstas por uma recorrente. A prevista é gravada com o vínculo e mantém o id. A que não está no mês devolve `DespesaNaoEncontrada`, inclusive a prevista cujo lugar foi ocupado por uma compra ligada à recorrente, e o mês que não existe, `MesInvalido`.

Recusar a aprovação não chama a ferramenta, e nada é gravado. Se algo mudou entre as duas etapas, a confirmação devolve o erro e não grava: a transação já paga outra despesa (`TransacaoJaVinculada`), a transação já pagou uma fatura (`TransacaoPagouFatura`), a transação entrou numa transferência própria (`TransacaoEmTransferenciaPropria`), a transação passou a ser um aporte (`TransacaoEhAporte`), a despesa já foi paga por outra saída (`DespesaJaPaga`) ou o resumo não confere (`ResumoDivergente`, que manda pedir a prévia de novo). Confirmar duas vezes devolve `TransacaoJaVinculada`. O vínculo gravado se desfaz pelo endpoint de desfazer o vínculo da API.

**Transferência própria.** A saída que está numa transferência entre as suas contas não é despesa nem pagamento de fatura: ela não aparece na `listar_transacoes_sem_vinculo`, nem no modo de avaliação, nem na `listar_candidatos_pagamento_fatura`, e a `prever_vinculo`, a `confirmar_vinculo`, a `vincular_automaticamente`, a `prever_pagamento_fatura` e a `confirmar_pagamento_fatura` devolvem o erro `TransacaoEmTransferenciaPropria`. Se ela não for uma transferência, desfaça-a antes pelo endpoint da API: a saída volta às listas e pode ser vinculada ou pagar a fatura. As transferências registradas mudam o grupo sem vínculo, então as medições do agente de antes e de depois delas não se comparam.

**Aporte.** A saída da conta para uma empresa sua, reconhecida pelo CNPJ ou por um alias cadastrado, é um aporte, e não uma despesa nem pagamento de fatura: ela não aparece na `listar_transacoes_sem_vinculo`, nem no modo de avaliação, nem na `listar_candidatos_pagamento_fatura`, e a `prever_vinculo`, a `confirmar_vinculo`, a `vincular_automaticamente`, a `prever_pagamento_fatura` e a `confirmar_pagamento_fatura` devolvem o erro `TransacaoEhAporte`. Na `vincular_automaticamente`, a trava do [vínculo automático](#vínculo-automático) responde antes: o aporte que não passa por ela sai com o erro dela, e não com `TransacaoEhAporte`. É a única mensagem de erro com um dado seu: a razão social da empresa, com os documentos mascarados, para o modelo dizer por causa de qual empresa recusou; o CNPJ e os aliases do cadastro não vão. A recusa registrada no log leva a mesma mensagem. Se a saída não for um aporte, corrija o CNPJ ou os aliases da empresa pela API: o reconhecimento é refeito a cada leitura, e a saída volta às listas. O cadastro de uma empresa também muda o grupo sem vínculo, então as medições do agente de antes e de depois dele não se comparam.

**Vínculo desfeito.** O par de transação e despesa cujo vínculo você já desfez não volta sozinho: a `prever_vinculo` devolve o erro `VinculoDesfeito`. Para refazê-lo, peça isso ao modelo, que chama a prévia de novo com `refazerVinculoDesfeito` verdadeiro. O último bloco do resumo traz então o aviso de que o vínculo já tinha sido desfeito, e é com ele que você aprova a `confirmar_vinculo`: um resumo sem o aviso, como o de uma prévia de antes de o vínculo ser desfeito, devolve `ResumoDivergente` e não grava. Confirmado, o par deixa de contar como desfeito. A sugestão do agente para um par desfeito é recusada pela mesma prévia.

**Compra de outra fatura.** A compra à vista do cartão só cobra a despesa do crédito que vence na mesma fatura que a trouxe: com a despesa de outro mês, a `prever_vinculo` e a `confirmar_vinculo` devolvem o erro `FaturaIncompativel`, que manda procurar a despesa no mês seguinte ou no anterior, ou perguntar em que mês a fatura da compra vence. A parcela não passa por essa conferência.

**Compra estornada.** Quando a mesma fatura já devolveu a compra inteira, a despesa vinculada a ela sai com o status `Estornado`, fica fora do balanço e não é paga com a fatura. O último bloco do resumo diz "A compra foi estornada na mesma fatura, e a despesa fica estornada.", na parcelada também "As parcelas seguintes ainda sem cobrança ficam canceladas.", quando há alguma, antes do aviso do vínculo desfeito, e a confirmação grava o vínculo e o estorno juntos. Ela registra também outros estornos das faturas importadas que ainda esperavam a cobrança, que o resumo não mostra. A regra que reconhece o estorno está no [modelo de domínio](modelo-de-dominio.md#invariantes-que-valem-saber).

**Compra em fatura paga.** Quando o pagamento da fatura já está registrado, a despesa vinculada à compra sai com o status `Pago` e o valor cobrado, e o resumo não muda. O vínculo dela não se desfaz antes de o pagamento da fatura ser desfeito.

Quem pede a aprovação é o cliente, por duas travas na `confirmar_vinculo`, na `confirmar_pagamento_fatura`, na `sincronizar_open_finance` e na `vincular_automaticamente` (detalhes em [harness.md](harness.md#ferramentas-do-servidor-mcp-que-gravam)):

| Cliente | O que faz ele perguntar |
|---|---|
| `claude` no terminal | a meta `anthropic/requiresUserInteraction` da ferramenta, em todos os modos, sem "não perguntar de novo" |
| Claude Code do app desktop | a regra `ask` do `.claude/settings.json` do projeto: no modo auto, ele ignora a meta |
| Claude Desktop | o pedido de permissão de toda chamada; nunca dê "permitir sempre" a uma ferramenta `confirmar_*`, à `sincronizar_open_finance` nem à `vincular_automaticamente` |
| [Agente de conciliação](agente-conciliacao.md#confirmação-no-terminal) | a pergunta no terminal, com o resumo de cada opção: ele só chama a `confirmar_vinculo` com a que você escolheu |

Em `dontAsk` e com `--permission-prompt-tool`, o Claude Code nega a chamada, e o vínculo não acontece.

**Modo de avaliação.** Com a feature flag `FeatureManagement:ModoAvaliacao` ligada (do `Microsoft.FeatureManagement`, desligada no `appsettings.json`), o servidor sobe só de leitura, sem nenhuma ferramenta que grava (as `confirmar_*`, a `sincronizar_open_finance` e a `vincular_automaticamente`, mesmo com a flag dela ligada), lê o mês com os vínculos do usuário com as despesas previstas reabertos em memória, ignora os vínculos desfeitos (barrar esses pares inflaria a taxa de acerto) e anuncia a `listar_vinculos_confirmados`, o gabarito. Só o agente o liga, pela variável de ambiente do processo que ele inicia, para [avaliar a taxa de acerto](agente-conciliacao.md#avaliar-a-taxa-de-acerto); nunca o ponha na configuração do servidor que o Claude Code usa.

## Vínculo automático

A **`vincular_automaticamente`** grava numa chamada só, sem prévia nem resumo a aprovar, o vínculo que o agente de conciliação sugeriu. Quem a chama é o código do agente, e não o modelo numa conversa: o vínculo que você aprova continua na `confirmar_vinculo`.

**A flag.** A ferramenta só é anunciada com a feature flag `FeatureManagement:VinculoAutomatico` ligada, e ela vem desligada no `appsettings.json`. Quem a liga é o agente, pela variável de ambiente do processo que ele inicia; nunca a ponha na configuração do servidor que o Claude Code ou o Claude Desktop usa. Se ela for ligada ali por engano, as [duas travas](harness.md#ferramentas-do-servidor-mcp-que-gravam) ainda fazem o Claude Code pedir a sua aprovação, e no Claude Desktop só resta o pedido de cada chamada. Com o modo de avaliação também ligado, ele vence, e a ferramenta não é anunciada.

**O que ela recebe:** os ids da transação e da despesa, o mês e o ano da despesa, a confiança e os critérios da sugestão, pelo nome exato do domínio (`Média`, com o acento). O vínculo fica gravado com a confiança, os critérios e a data, e a despesa prevista é gravada com ele.

**O que ela recusa.** O servidor refaz a regra sobre as despesas do mês, gravadas e previstas, e, na recusa, devolve o erro sem gravar nada. Estes são os que decidem o vínculo automático; os demais são os do [vínculo em duas etapas](#vínculo-em-duas-etapas):

| Erro | Quando |
|---|---|
| `SugestaoInvalida` | a confiança é `Baixa` ou desconhecida, ou os critérios faltam ou trazem um desconhecido |
| `BeneficiarioNaoIdentificado` | o texto da saída não é um alias do beneficiário da despesa |
| `DespesaNaoAguardaVinculo` | a despesa é de outro mês, já está paga ou já foi cobrada |
| `VinculoAmbiguo` | outra saída livre ou outra despesa pendente do mesmo beneficiário, gravada ou prevista, disputa o par no mês; a saída numa transferência própria e o aporte não disputam |
| `VinculoDesfeito` | você já desfez o vínculo desse par, e só a `confirmar_vinculo` o refaz |

O mês é o da data, na saída da conta, e o do vencimento da fatura, na compra do cartão. O valor diferente do previsto não impede o vínculo. Como na `confirmar_vinculo`, gravar a compra do cartão também registra os estornos das faturas importadas que esperavam a cobrança, e as despesas deles ficam estornadas. A regra completa está no [modelo de domínio](modelo-de-dominio.md#invariantes-que-valem-saber). O vínculo automático se desfaz como o confirmado, pelo endpoint de desfazer o vínculo da API.

## Pagamento da fatura em duas etapas

O pagamento registra que uma saída da conta pagou a fatura do cartão, que precisa ter sido importada, e vale para todos os cartões da mesma fatura (mesmo banco e mesmos dias de fechamento e de vencimento, como os finais do C6) no mês em que ela vence. As despesas não são alteradas: as cobradas nela passam a sair pagas em todas as leituras, com o valor cobrado, também as que forem cobradas depois. A despesa só prevista, que ainda não tem cobrança, fica de fora até ser cobrada. Como no vínculo, só a segunda chamada grava, e com as mesmas travas de aprovação:

1. **`listar_cartoes`** devolve os cartões, com id, banco, final e dias, para o modelo achar o cartão da fatura. Qualquer cartão da mesma fatura serve.
2. **`prever_pagamento_fatura`** recebe o id da saída, o id do cartão e o mês e o ano do vencimento, aplica o pagamento em memória e devolve a saída, as despesas pagas, o total e um `resumo` em linhas, com os documentos mascarados e sem ids. Nada é gravado.
3. **`confirmar_pagamento_fatura`** recebe o `resumo` da prévia, primeiro nos argumentos, e os mesmos ids e mês. O servidor refaz o pagamento do zero e só grava se o resumo recalculado for o mesmo.

O resumo segue o formato, o bloco de código e a conferência do [vínculo](#vínculo-em-duas-etapas), com a fatura no segundo bloco (valores fictícios):

```text
Saída
Valor: R$ 1.250,00
Data: 10/05/2026
Descrição: Pagamento de fatura
Contraparte: BANCO EXEMPLO

Fatura
Total das despesas: R$ 1.270,00
Mês de vencimento: 05/2026
Banco: Banco Exemplo
Cartão: final 1234
Despesas: 12

A fatura tem 1 estorno sem cobrança, no total de R$ 20,00, que não foi descontado.
```

O cartão é o informado na chamada. Sem despesa cobrada, saem `Total das despesas: R$ 0,00` e `Despesas: nenhuma cobrada até agora`.

**Candidatos.** A **`listar_candidatos_pagamento_fatura`** recebe o mês e o ano do vencimento e devolve, sem gravar, as saídas da conta que provavelmente pagaram as faturas que vencem nesse mês, sem que esse pagamento esteja registrado: a saída tem exatamente o valor do total da fatura e a data de 7 dias antes a 7 dias depois do vencimento que a importação da fatura gravou, e só vale o par sem empate. Cada candidato traz a saída (a transação, como no `listar_transacoes`), o `idCartao` de um cartão da fatura, o banco, o mês, o vencimento e o total, sem o final do cartão nem dados da conta; o modelo segue com o `prever_pagamento_fatura` usando o id da saída, o `idCartao` e o mês e o ano do vencimento. A fatura sem importação no mês, a já paga por uma saída, a saída que já pagou alguma despesa ou fatura, a que está numa transferência própria e o aporte ficam de fora.

**Estornos.** A despesa estornada, cuja compra a fatura devolveu, não é paga nem entra no total. O estorno que nenhuma despesa guarda (o parcial, o de uma compra de outra fatura, o de uma compra ainda sem despesa e o que empata com outro) não é descontado, e o último bloco do resumo avisa isso. Ele pode explicar um total maior que o valor da saída. Vão ao modelo só a quantidade e a soma deles.

Uma cobrança ou um estorno que chegou entre as duas etapas muda o resumo, e a confirmação devolve `ResumoDivergente` sem gravar. Confirmar duas vezes não grava de novo e devolve o mesmo resultado, com todas as despesas que a saída paga no mês, e não só as novas; o cartão que entrou na fatura depois do pagamento passa a ser coberto. A fatura sem importação no mês devolve `FaturaNaoImportada`, que costuma indicar o mês ou o cartão errado; a transação que já paga ou cobra uma despesa, `TransacaoJaVinculada`; a saída que já pagou outra fatura, `TransacaoPagouOutraFatura`, a que está numa transferência própria, `TransacaoEmTransferenciaPropria`, a que é um aporte, `TransacaoEhAporte`, e a fatura que outra saída já pagou, `FaturaPagaPorOutraSaida`. O pagamento gravado se desfaz pelo endpoint de desfazer o pagamento da fatura da API.

**Cliente novo.** A trava humana é do host, não do servidor: o servidor só declara a meta e confere o resumo. Antes de registrar o servidor num cliente novo (um bot de WhatsApp, Telegram ou Discord, por exemplo), confira como ele confirma: ele precisa honrar a meta com uma confirmação que não passe pelo modelo, como um botão do chat tratado pelo próprio bot, e não o modelo interpretando a resposta do usuário.

## Sincronização do Open Finance

A **`sincronizar_open_finance`** traz do Open Finance, pela Pluggy, o que é novo nas conexões configuradas em `Pluggy:Itens` (veja os [pré-requisitos](#pré-requisitos)): grava o extrato de cada conta e as faturas fechadas novas de cada cartão. É a mesma sincronização do `POST sincronizacoes` da API.

- **Uma chamada só, com aprovação.** Não há prévia: o que faltar cadastrar (beneficiários sem alias, por exemplo) se resolve depois da importação. O cliente pede a sua aprovação antes de chamá-la, com as mesmas travas das confirmações, e o pedido mostra só o período. Recusado, nada é lido nem gravado.
- **O período é opcional**, em `inicio` e `fim`, no formato AAAA-MM-DD, os dois juntos. Vazios, valem os períodos padrão de cada conta e cartão. O início pode ser qualquer data passada, e um período que termina depois de hoje volta como erro, sem chamar a Pluggy. Serve para trazer o que a Pluggy guarda de antes dos 12 meses do padrão e para reler o trecho de uma conta que voltou com `periodoNaoImportado`.
- **O que volta:** por conexão, o banco, a falha da autorização e os avisos de consentimento e de atualização; de cada conta, o tipo, o final, o período, as contagens, os beneficiários sem alias, o período não importado e o aviso da soma; de cada cartão, o final do principal, o período, as faturas novas, com o vencimento e as contagens de cada final, e o aviso de cada fatura importada, nova ou antiga, que não soma o total cobrado pelo banco, com o vencimento, o total e quanto falta ou sobra ([pluggy.md](pluggy.md#o-total-da-fatura)). O total serve para achar a saída que pagou essa fatura, que não aparece entre os candidatos. Conta ou fatura recusada traz só o código da recusa; o detalhe sai no log e no `POST` da API.
- **O que não volta:** nenhum campo de transação (descrição, valor, contraparte, data de lançamento), nenhum id interno, o itemId da Pluggy nem o número inteiro da conta ou do cartão.
- **É idempotente.** O que já foi gravado não se repete, e cada conta e cada fatura grava no seu commit: se a chamada for interrompida, a próxima continua de onde parou.
- **Cota.** Cada chamada faz as mesmas leituras do `POST` da API e do worker diário, inclusive as faturas de cada cartão (`GET /bills`). Ler mais vezes devolve o mesmo dado e, pela documentação da Pluggy, não gasta cota, com a ressalva do `/bills` ([pluggy.md](pluggy.md#na-prática)). A descrição da ferramenta pede que o modelo só a chame quando você pedir.

Se a Pluggy recusar as credenciais, não achar uma conexão ou estiver fora do ar, a ferramenta devolve só o erro, com o que fazer: conferir ou atualizar a seção `Pluggy` dos User Secrets do servidor, ou tentar mais tarde.

## Processamento dos eventos

A importação grava eventos que o worker trata depois: é ele que liga as compras do cartão às despesas fixas, vincula as parcelas, registra os estornos e reconhece as transferências próprias. A **`verificar_processamento`** diz se ele terminou, sem parâmetros e sem gravar nada, em duas contagens:

- **`pendentesSemFalha`**: os eventos que ainda não foram tratados nem falharam. O worker procura novos a cada 5 segundos. Se a contagem não baixa, ele está parado ou atrasado.
- **`pendentesComFalha`**: os que falharam ao menos uma vez e continuam sem tratar. O worker tenta cada um de novo e desiste depois de 10 falhas, então essa contagem pode não zerar sozinha. O motivo está no log do worker.

Com as duas em zero, o worker tratou tudo o que já foi gravado. Uma sincronização ainda em andamento, como a que ele faz ao subir, pode gravar mais. As contagens são da fila inteira, de todos os usuários e tipos de evento, e por isso a ferramenta não depende do `Mcp:IdUsuario`. O tipo, o conteúdo e o erro do evento não saem.

## Roteiro de conferência

Faça as perguntas em ordem, numa conversa nova, em cada cliente. Troque `<mês>` por um mês com transações importadas.

| Pergunta | Ferramenta esperada | O que conferir |
|---|---|---|
| "O servidor do controle financeiro está de pé?" | `verificar_servidor` | banco `disponivel` |
| "O worker já terminou de tratar o que a importação trouxe?" | `verificar_processamento` | as contagens `pendentesSemFalha` e `pendentesComFalha`, as duas em zero com o worker de pé e a fila tratada |
| "Quais transações tive em `<mês>`?" | `listar_transacoes` | as transações das contas e dos cartões, com data, valor, descrição e contraparte |
| "Quais despesas fixas ainda estão pendentes em `<mês>`?" | `listar_despesas_fixas` | as despesas fixas vigentes no mês, cada uma com a despesa dele, inclusive a só prevista, e o status (Pago, Pendente ou Estornado); a do cartão com a fatura já importada e sem compra ligada vem com `aConferir` |
| "Como está o balanço de `<mês>`?" | `balanco_mensal` | as entradas do mês, com o total, a receita (empresas, rendimentos e terceiros) e o que não é receita (contas próprias, devolução de aporte e capital de investimento), que juntos somam o total; a receita a receber, uma estimativa do que falta para empresas e rendimentos chegarem à mediana dos 3 meses anteriores ao corrente que possuem extrato, zero no mês passado; total pago, total pendente, com as despesas só previstas, e saldo previsto, a receita mais a receita a receber, menos os dois totais. Os limites estão no passo 9 da [`fechar-mes`](../.claude/skills/fechar-mes/SKILL.md). Não aparecem nomes, CNPJ nem descrições |
| "Quais saídas de `<mês>` ainda não estão vinculadas a nenhuma despesa?" | `listar_transacoes_sem_vinculo` | só saídas, com id, data, valor, descrição e contraparte; a já vinculada a uma despesa, a compra que cobrou uma despesa, a que pagou uma fatura, a que está numa transferência própria, o aporte numa empresa sua e as entradas não aparecem |
| "Quais despesas de `<mês>` ainda esperam a transação que as pagou?" | `listar_despesas_pendentes` | cada despesa pendente, inclusive a só prevista, com o beneficiário (nome e aliases, sem id); a do cartão com a fatura já importada e sem compra ligada vem com `aConferir`; a paga e a do cartão já cobrada por uma compra não aparecem |
| "Quais saídas de `<mês>` parecem pagar as despesas pendentes?" | `listar_transacoes_sem_vinculo` e `listar_despesas_pendentes` | sugestões de pares transação e despesa, pelo alias do beneficiário, valor e data, sem gravar nada |
| "Vincule a saída `<saída>` à despesa `<despesa>`", e recuse o pedido de aprovação | `prever_vinculo` e o pedido da `confirmar_vinculo` | o resumo nos argumentos do pedido, com a saída e a despesa em blocos e um dado por linha, sem `\n` escrito; recusado, a despesa continua pendente |
| A mesma pergunta, aceitando o pedido | `prever_vinculo` e `confirmar_vinculo` | o pedido aparece também no modo auto; aceito, a despesa fica paga pela saída |
| "Vincule a compra `<compra estornada>` à despesa `<despesa>`", com uma compra que a mesma fatura devolveu, e recuse o pedido | `prever_vinculo` e o pedido da `confirmar_vinculo` | o resumo começa por `Compra`, e o último bloco diz que ela foi estornada; recusado, a despesa continua pendente |
| "Quais cartões eu tenho?" | `listar_cartoes` | os cartões com banco, final e dias de fechamento e de vencimento |
| "A saída `<saída>` pagou a fatura do `<banco>` que vence em `<mês>`", e recuse o pedido de aprovação | `listar_cartoes`, `prever_pagamento_fatura` e o pedido da `confirmar_pagamento_fatura` | o resumo em linhas nos argumentos do pedido, com o total das despesas, o mês, o banco, o final e a quantidade no bloco da fatura, e o aviso dos estornos sem cobrança, se a fatura tiver algum; recusado, as despesas continuam pendentes |
| A mesma pergunta, aceitando o pedido | `prever_pagamento_fatura` e `confirmar_pagamento_fatura` | o pedido aparece também no modo auto; aceito, as despesas cobradas da fatura ficam pagas pela saída, com o valor cobrado |
| "Quais saídas pagaram as faturas que vencem em `<mês>`?" | `listar_candidatos_pagamento_fatura` | cada candidato com a saída, o banco, o vencimento e o total igual ao valor da saída, sem o final do cartão; a fatura já paga não aparece |
| "Sincronize o Open Finance", e recuse o pedido de aprovação | o pedido da `sincronizar_open_finance` | o período nos argumentos do pedido (vazio, sem período pedido); recusado, nada é gravado |
| A mesma pergunta, aceitando o pedido | `sincronizar_open_finance` | o pedido aparece também no modo auto; aceito, o relato traz as conexões, as contas e os cartões, sem descrição nem id, e com valor só no aviso da fatura que não fecha: o total cobrado e quanto falta ou sobra |

`banco indisponivel` no primeiro passo indica o Postgres parado ou a conexão errada no User Secret; uma ferramenta de leitura que falha com o banco disponível indica o `Mcp:IdUsuario` ausente.
