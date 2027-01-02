# Agente de conciliação

Como rodar o agente de conciliação (`src/ControleFinanceiro.Agente`, com o host de linha de comando `src/ControleFinanceiro.Agente.Cli`), ler a saída dele e [medir a taxa de acerto](#avaliar-a-taxa-de-acerto). Para cada saída de um mês ainda sem vínculo, o agente sugere a despesa pendente mais provável, com um nível de confiança, os critérios e o motivo. As sugestões saem no stdout e, no terminal, ele [pergunta qual vínculo gravar](#confirmação-no-terminal): por padrão, **nada é gravado sem a sua escolha**. Com o [limiar do vínculo automático](#vínculo-automático) configurado, as que o atingem viram vínculo sem perguntar.

## Como funciona

O agente é um cliente MCP do servidor publicado: sobe o processo do servidor por stdio e recebe os dados só pelas ferramentas dele, que já entregam a projeção mínima e a máscara dos documentos. Ao modelo, pela Claude API, são oferecidas só:

- as listagens `listar_transacoes_sem_vinculo` e `listar_despesas_pendentes`, sempre com o mês e o ano da conciliação;
- as ferramentas locais `registrar_sugestao` e `registrar_sem_sugestao`, com que o modelo registra a decisão de cada transação.

A ferramenta local aceita só transações e despesas das listagens da conversa, uma despesa por transação e cada despesa para uma transação só, e até 2 alternativas, que não ocupam a despesa. Ela confere o par da sugerida e o de cada alternativa na `prever_vinculo` do servidor, cujo resultado não vai ao modelo. O mês da despesa que ela recebe é o da conciliação, e o modelo não o informa. O modelo recebe só se o registro foi aceito e, na recusa, o motivo (um código fixo). A conversa termina quando o modelo responde sem chamar ferramenta.

**A compra à vista cuja fatura vence em outro mês fica sem sugestão.** O agente a lista pelo mês da data dela, com as despesas desse mesmo mês, e a prévia recusa a despesa que não vence na fatura da compra. Vincule-a à mão, pela `prever_vinculo` com o mês em que a fatura vence.

Quando o servidor ou o modelo falham:

- **a conversa falha**, sem outra ida ao modelo e sem gravar vínculo nenhum, quando uma listagem não traz a lista: o servidor devolveu erro, a ferramenta lançou nele (como com o banco fora do ar) ou ele caiu. Um mês sem transações traz a lista vazia e termina com sucesso. Ela falha também ao passar do `Agente:MaximoIteracoes`;
- **a conversa segue** quando a falha é na `prever_vinculo`: o modelo recebe a recusa `PreviaIndisponivel`, diferente da `VinculoIncompativel` do par que o servidor recusou e da `AlternativaInvalida`, a mesma recusa na alternativa, e passa para a próxima transação. A que ficou sem conferência, mesmo que só de uma alternativa, não aceita outro registro e sai em `naoAvaliadas`;
- **o processo termina com exceção**, que vai ao stderr e ao log, quando o servidor não sobe ou cai antes de anunciar as ferramentas e quando a chamada à Claude API falha.

## Vínculo automático

O `Agente:LimiarVinculoAutomatico`, no `appsettings.json` do host, diz a partir de que confiança a sugestão vira vínculo sem perguntar: `Média` ou `Alta`, sem diferenciar maiúsculas nem acentos. Vazio, como vem, o desliga, e outro valor, a `Baixa` inclusive, impede a partida. Antes de ligá-lo, veja o `porLimiarVinculoAutomatico` do [`avaliar`](#avaliar-a-taxa-de-acerto) em meses já conciliados: ele diz, para cada limiar, quantas das sugestões que o agente mandaria gravar estariam erradas.

Com o limiar:

1. O agente sobe o servidor com a flag `FeatureManagement:VinculoAutomatico` e confere, antes da conversa, se ele anuncia a `vincular_automaticamente`. O servidor publicado antes dela faz a conciliação falhar sem gastar tokens: rode `pwsh scripts/PublicarMcp.ps1`.
2. A conversa é a mesma: o modelo não recebe essa ferramenta nem sabe do limiar.
3. Quando a conversa termina, o código do agente manda ao servidor, uma por vez, as sugestões que atingem o limiar. O servidor refaz a regra e recusa o que não for um [par sem disputa](servidor-mcp.md#vínculo-automático). A parcela o agente também lista pelo mês da data dela, e o servidor a confere no mês em que a fatura vence: a sugestão de uma despesa do mês da compra, quando a fatura vence noutro, é recusada aqui, a não ser que a despesa também tenha parcela pendente no mês da fatura. A da compra à vista nem chega a este passo, porque a [prévia já a recusou](#como-funciona).
4. A sugestão abaixo do limiar, a que tem alternativas, qualquer que seja a confiança, e a que o servidor recusou ou em que ele falhou, fica pendente, sem impedir as outras, e vai à [pergunta no terminal](#confirmação-no-terminal).

O vínculo gravado guarda a confiança, os critérios e a data, e se desfaz como qualquer outro. A gravação interrompida no meio, como por um Ctrl+C, mantém os vínculos já gravados, e o último deles pode não ter aparecido na saída, se a interrupção chegou durante a chamada ao servidor.

## Confirmação no terminal

Quando a conversa termina, e depois do vínculo automático, se ele estiver ligado, o agente pergunta sobre cada sugestão pendente, com ou sem limiar:

```text
Qual destes vínculos gravar?

  1. Saída
     Valor: R$ …
     Data: …
     Descrição: …
     Contraparte: …

     Despesa
     Valor previsto: R$ …
     Mês de referência: …
     Descrição: …

  2. Saída
     …

Número da opção, ou Enter para nenhuma:
```

- **As opções** são a despesa sugerida e as alternativas, nessa ordem, cada uma com o [resumo da `prever_vinculo`](servidor-mcp.md#vínculo-em-duas-etapas), refeita na hora da pergunta. Sai da lista a que não serve mais, como a despesa que uma resposta anterior já ocupou. Sem nenhuma opção, ou quando o servidor falha na prévia de uma delas, não há pergunta, e a sugestão fica pendente com o motivo.
- **Só o número de uma opção grava**, pela `confirmar_vinculo`, com o resumo que você leu. Enter, `0` ou qualquer outra resposta não grava nada, e a sugestão fica pendente. O que você digitou antes de a pergunta aparecer é descartado. O servidor refaz o vínculo e recusa o que mudou desde a pergunta.
- **O vínculo é seu, e não do agente**: fica sem o registro de vínculo automático e, se a despesa nasceu de uma recorrente, conta no gabarito da [avaliação](#avaliar-a-taxa-de-acerto).
- **Sem terminal não há pergunta**: com a entrada ou o stderr redirecionado, todas saem como pendentes no relato. Para vinculá-las, use a `confirmar_vinculo` pelo servidor MCP.
- **O Ctrl+C** durante a pergunta não grava a sugestão da vez e encerra o agente com exceção, sem o relato. Os vínculos já gravados ficam.

Os resumos vão ao stderr, fora do log, e por isso não chegam ao Seq. As linhas de cada resumo aparecem recuadas, para nenhuma parecer outra opção, e os caracteres invisíveis, como os de controle, saem do texto mostrado. A confirmação leva o resumo como o servidor o escreveu.

## Pré-requisitos

1. **Servidor MCP pronto**: Postgres de pé, User Secrets do servidor (conexão, `Mcp:IdUsuario` e a Pluggy) e o servidor publicado em `artifacts/mcp/`, como no [docs/servidor-mcp.md](servidor-mcp.md#pré-requisitos). O agente usa os dados do usuário do servidor.
2. **Despesas fixas cadastradas**: o agente casa as saídas com as despesas pendentes, que incluem a prevista de cada despesa fixa vigente no mês, que só o vínculo grava. Sem nenhuma pendente, toda transação sai sem sugestão. Na despesa fixa no crédito cuja fatura do mês já foi importada, o worker liga a compra que a fatura trouxe e, quando não há compra ou há dúvida, a despesa continua pendente, com `aConferir`. Depois de o worker tratar a importação, é o usuário que confere se houve a compra e que confirma, pela API, a que ficou em dúvida (`GET /api/despesas-recorrentes/{idDespesaRecorrente}/compras-candidatas` e `POST /api/despesas/{idDespesa}/recorrente`).
3. **Chave da Claude API nos User Secrets do host**, criada no Console em API keys ("Use an API key"). O login do `ant auth login` não serve: o host exige a chave.

   ```powershell
   dotnet user-secrets set "Anthropic:ApiKey" "<chave>" --project src/ControleFinanceiro.Agente.Cli
   ```

## Como rodar

A partir da raiz do repositório, de onde parte o `Agente:Servidor:CaminhoDll` do `appsettings.Development.json`:

```powershell
dotnet run --project src/ControleFinanceiro.Agente.Cli -- <mes> <ano>
```

As opções são validadas na partida, e também os sinks do Serilog: sem a `ApiKey`, sem o `Modelo`, com limites que não sejam positivos, com um limiar do vínculo automático que não seja `Média` nem `Alta`, sem a DLL do servidor ou com a `Url` preenchida (o transporte HTTP ainda não é suportado), o host não sobe e escreve no stderr a chave da configuração e o problema, sem o valor. O modelo e os limites ficam no `appsettings.json` do host (`Agente:Modelo`, `Agente:MaximoIteracoes`, `Agente:MaximoTokens`), e também o [`Agente:LimiarVinculoAutomatico`](#vínculo-automático).

**Para fechar o mês inteiro**, use no Claude Code a skill [`/fechar-mes <mes> <ano>`](../.claude/skills/fechar-mes/SKILL.md): ela sincroniza o Open Finance, espera o worker, roda o agente, resolve com você os vínculos e os pagamentos de fatura e mostra o balanço. Quem roda o agente nela é o `scripts/fechamento-mes/conciliar-mes.mjs`, sem terminal, e por isso as sugestões saem pendentes para você decidir na conversa. O script entrega à conversa só ids, confiança, critérios, alternativas, contagens e a `falha` de cada pendente. Ele omite o `motivo` da sugestão e o da transação sem sugestão, o stderr e qualquer outra linha. Quando o agente falha, mostra uma mensagem fixa, os vínculos já gravados e o comando para você ver o erro no terminal.

## Saída

O stdout é JSON Lines: uma linha por sugestão aceita, assim que o modelo a registra, uma por vínculo gravado, assim que o servidor o grava, e o relato na última. A [pergunta](#confirmação-no-terminal) vai ao stderr. O log (Serilog) vai ao stderr, a `logs/agente-.log`, na pasta do host, e ao Seq local, com o `service.name` `agente`, do mesmo jeito que o do [servidor MCP](servidor-mcp.md#seq). O servidor que o agente sobe manda o próprio log com o `service.name` `mcp`. A chave de ingestão vai nos User Secrets do host:

```powershell
dotnet user-secrets set "Seq:ApiKey" "<chave>" --project src/ControleFinanceiro.Agente.Cli
```

```json
{"tipo":"sugestao","idTransacao":"…","idDespesa":"…","confianca":"Média","criterios":["Beneficiario","AliasExtrato","Data"],"motivo":"…","alternativas":["…"]}
{"tipo":"sugestao","idTransacao":"…","idDespesa":"…","confianca":"Alta","criterios":["AliasExtrato","Valor"],"motivo":"…","alternativas":[]}
{"tipo":"sugestao","idTransacao":"…","idDespesa":"…","confianca":"Baixa","criterios":["Data"],"motivo":"…","alternativas":[]}
{"tipo":"vinculo","origem":"automatico","idTransacao":"…","idDespesa":"…","confianca":"Alta"}
{"tipo":"vinculo","origem":"escolhido","idTransacao":"…","idDespesa":"…","confianca":null}
{"tipo":"relato","aceitas":3,"vinculadas":2,"pendentes":[{"idTransacao":"…","idDespesa":"…","falha":null}],"semSugestao":[{"idTransacao":"…","motivo":"…"}],"naoAvaliadas":[],"tokensEntrada":14180,"tokensSaida":3539}
```

- `confianca`: `Baixa`, `Média` ou `Alta`; `criterios`: `Beneficiario`, `AliasExtrato`, `Valor` e `Data`.
- `alternativas`: até 2 outras despesas que também podem ser a certa, da mais provável para a menos. Vazia quando o modelo não teve dúvida.
- `origem`: `automatico`, o vínculo da sugestão que atingiu o limiar, ou `escolhido`, o que você escolheu no terminal, que sai com a `confianca` nula.
- `vinculadas`: quantas das aceitas viraram vínculo, das duas origens; `pendentes`: as outras, que dependem de você. A `falha` diz por que o servidor não gravou, ou por que não se pôde perguntar, e é nula quando nem se tentou gravar. Se ela diz que a `vincular_automaticamente` ou a `confirmar_vinculo` falhou, sem um erro do servidor, a resposta se perdeu: confira no balanço se o vínculo não foi gravado. Se foi a `prever_vinculo`, a pergunta não foi feita; com o limiar ligado, confira também, porque essa falha substitui a da `vincular_automaticamente`.
- `naoAvaliadas`: transações listadas que o modelo não tratou ou cuja prévia o servidor não fez, sem dizer qual dos dois. Vazio é o esperado.
- Código de saída: `0` com o relato, `1` com configuração inválida, servidor que não anuncia as ferramentas esperadas, listagem ou gabarito que falhou ou conversa que não terminou (as sugestões já escritas ficam), `2` com argumentos errados, ano sem quatro dígitos, mês inválido ou período invertido, antes de subir o servidor. O motivo vai ao stderr. O [processo que termina com exceção](#como-funciona) não usa nenhum deles.

## Avaliar a taxa de acerto

O subcomando `avaliar` mede o agente em um ou mais meses já conciliados, comparando cada decisão dele com os vínculos que você confirmou:

```powershell
dotnet run --project src/ControleFinanceiro.Agente.Cli -- avaliar <mes> <ano> [<mesFinal> <anoFinal>]
```

Com o mês e o ano finais, ele avalia todos os meses do período, do primeiro ao último, um por vez. Não há limite de meses, e cada um gasta os tokens de uma conciliação.

O agente sobe o servidor em **modo de avaliação** (a feature flag `FeatureManagement:ModoAvaliacao`, que ele liga por variável de ambiente no processo): só leitura, sem nenhuma ferramenta `confirmar_*`, e com os vínculos do usuário com as despesas previstas do mês reabertos em memória. As listagens trazem as saídas e as despesas previstas como se esses vínculos não existissem, e a conversa com o modelo é a mesma da conciliação: as mesmas ferramentas, com o mesmo schema e a mesma descrição. Só a prévia muda: ela aceita o par cujo vínculo o usuário já desfez, porque barrá-lo inflaria a taxa de acerto. **Nada é gravado**, mesmo com o limiar do vínculo automático configurado, e o banco segue vinculado depois.

**O gabarito** é lido na hora, a cada avaliação, pela `listar_vinculos_confirmados`, que só existe no modo de avaliação e que o agente chama sem mandar o resultado ao modelo. Ele traz os vínculos confirmados das despesas nascidas das recorrentes (a simples paga por uma saída e a adiada cobrada por uma compra). A despesa só prevista não tem vínculo e não entra: o vínculo a teria gravado. Ficam de fora as parcelas, que a conciliação automática vincula, as despesas lançadas avulsas, as compras da fatura ligadas a uma recorrente, mesmo quando você confirmou a ligação, porque a despesa tem a descrição e o valor da própria compra e o acerto seria fácil demais, e os vínculos automáticos do agente, que também não voltam às listagens: ele seria medido contra as próprias decisões. Um vínculo confirmado errado conta como erro do agente. É o caso da compra à vista vinculada à despesa de outra fatura, que o servidor hoje recusa: o par ainda gravado conta na taxa quando a despesa é do mês da data da compra, e o agente não tem como acertá-lo. Antes de avaliar, desfaça esse vínculo. A saída vinculada que também está numa transferência própria, ou que passou a ser um aporte numa empresa sua, fica fora da listagem, e portanto da taxa, mas a despesa dela volta como pendente e pode atrair uma sugestão errada: antes de avaliar, desfaça o vínculo ou, se ela for mesmo uma despesa, desfaça a transferência ou corrija o CNPJ ou os aliases da empresa. Sem o gabarito ou sem uma das listagens, a avaliação falha com o motivo, sem relatório.

Cada transação listada cai num grupo e ganha um resultado:

| Grupo | Quando | Resultados |
|---|---|---|
| `ComVinculoNoMes` | o gabarito tem o par, com a despesa no mês | `Acerto` (a despesa do gabarito), `Erro` (outra), `SemSugestao`, `NaoAvaliada` |
| `SemVinculo` | o gabarito não tem par | `SemSugestao` (o certo), `SugestaoIndevida`, `NaoAvaliada` |
| `ForaDoMes` | o par existe, mas a despesa é de outro mês, como a compra do cartão cuja fatura vence no mês seguinte ou a saída da conta que pagou com atraso a do mês anterior | os mesmos do `ComVinculoNoMes`, contados à parte |

A **taxa de acerto** é a dos acertos sobre o grupo `ComVinculoNoMes`. O **efeito da máscara** sai no recorte `apenasDocumento`: as transações em que só o documento mascarado liga a saída ao beneficiário, sem o nome nem um alias dele no texto.

**Antes de confiar na taxa, confira o `naoAvaliada`** dos grupos: ele conta no total e baixa a taxa. Acima de zero, veja no log do servidor se alguma prévia falhou, ou se ele caiu no meio da conversa, e avalie de novo.

A saída é JSON Lines, sem texto de transação nem de despesa: em cada mês, uma linha por transação avaliada e a `avaliacao`, com os agregados dele, e, com mais de um mês, a `avaliacaoPeriodo` na última, com as mesmas chaves. Exemplo de dois meses, com as linhas do segundo omitidas:

```json
{"tipo":"transacaoAvaliada","idTransacao":"…","idDespesaEsperada":"…","idDespesaSugerida":"…","confianca":"Alta","limiaresVinculoAutomatico":["Média","Alta"],"grupo":"ComVinculoNoMes","resultado":"Acerto","apenasDocumento":false}
{"tipo":"avaliacao","meses":["03/2026"],"modelo":"…","taxaAcerto":1,"comVinculoNoMes":{"acerto":1,"erro":0,"semSugestao":0,"naoAvaliada":0,"sugestaoIndevida":0,"total":1},"semVinculo":{…},"foraDoMes":{…},"porConfianca":{"Baixa":{…},"Média":{…},"Alta":{…}},"porLimiarVinculoAutomatico":{"Média":{…},"Alta":{"acerto":1,"erro":0,"semSugestao":0,"naoAvaliada":0,"sugestaoIndevida":0,"total":1,"taxaSugestoesErradas":0}},"apenasDocumento":{…},"taxaAcertoApenasDocumento":null,"despesasComTransacaoForaDoMes":0,"tokensEntrada":23294,"tokensSaida":4463}
{"tipo":"avaliacaoPeriodo","meses":["03/2026","04/2026"],"modelo":"…","taxaAcerto":1,"comVinculoNoMes":{"acerto":3,"erro":0,"semSugestao":0,"naoAvaliada":0,"sugestaoIndevida":0,"total":3},"semVinculo":{…},"foraDoMes":{…},"porConfianca":{"Baixa":{…},"Média":{…},"Alta":{…}},"porLimiarVinculoAutomatico":{"Média":{…},"Alta":{"acerto":3,"erro":0,"semSugestao":0,"naoAvaliada":0,"sugestaoIndevida":0,"total":3,"taxaSugestoesErradas":0}},"apenasDocumento":{…},"taxaAcertoApenasDocumento":null,"despesasComTransacaoForaDoMes":0,"tokensEntrada":47120,"tokensSaida":9015}
```

- `porConfianca`: os grupos `ComVinculoNoMes` e `SemVinculo` por nível da sugestão; sem sugestão e não avaliada não têm nível.
- `limiaresVinculoAutomatico`: os limiares com que a sugestão seria mandada gravar sem perguntar. Vazia sem sugestão, com alternativa ou com confiança `Baixa`.
- `porLimiarVinculoAutomatico`: para cada valor possível do [`Agente:LimiarVinculoAutomatico`](#vínculo-automático), as sugestões que o agente mandaria gravar, dos três grupos. O limiar `Média` inclui as de confiança `Alta`. A `taxaSugestoesErradas` é a das erradas (`erro` e `sugestaoIndevida`) sobre o total, nula quando nenhuma seria gravada. O `foraDoMes` entra, embora fique fora da taxa de acerto, porque o vínculo errado dele também seria mandado gravar.
- `despesasComTransacaoForaDoMes`: despesas do mês cuja transação do gabarito é de outro mês, que a avaliação do mês não alcança.
- `meses` e `modelo`: os meses que a linha soma e o nome do modelo configurado no `Agente:Modelo`, e não a versão que a API respondeu.

**A taxa por limiar é das sugestões que o agente mandaria gravar, e não dos vínculos que o servidor gravaria.** A [trava do servidor](servidor-mcp.md#vínculo-automático), que recusa o par com disputa, não roda na avaliação e barraria parte delas. A quantidade de erros é, por isso, um máximo, e a taxa entre os vínculos gravados pode ser maior ou menor.

**No período**, as contagens dos meses se somam e as taxas saem da soma, e não da média das taxas. Nenhuma transação conta duas vezes, porque cada uma está só no mês da data dela. O par da transação de um mês com a despesa de outro pode aparecer no `foraDoMes` do primeiro e no `despesasComTransacaoForaDoMes` do segundo: não some um com o outro.

**Se um mês falha**, o comando para nele, escreve `A avaliação de MM/AAAA falhou: <motivo>` no stderr e sai com `1`. As linhas dos meses anteriores já saíram, e a `avaliacaoPeriodo` não: ela só existe com todos os meses avaliados. Quando a falha é da subida do servidor ou da chamada à Claude API, o [processo termina com exceção](#como-funciona), sem essa mensagem e com outro código de saída: o mês que falhou é o primeiro do período sem a linha `avaliacao`.

**Só os números agregados, com os meses e o modelo, saem da máquina.** A saída da avaliação sobre dados reais não entra em issue, PR nem commit, nem as linhas por transação: só as linhas `avaliacao` e `avaliacaoPeriodo`.

## O que vai à Claude API

O prompt de sistema fixo, o mês e o ano, os resultados das duas listagens (os tipos de saída do servidor: da transação, id, data, valor, descrição e contraparte mascaradas; da despesa pendente, os campos da despesa, o nome e os aliases do beneficiário e a indicação `aConferir`) e a resposta das ferramentas locais. Não vão o resultado da `prever_vinculo`, da `vincular_automaticamente` nem da `confirmar_vinculo`, a sua escolha no terminal, o limiar, a sugestão, mensagem de exceção, conta, agência, saldo, categoria nem forma de pagamento. As regras estão em [`src/ControleFinanceiro.Agente/CLAUDE.md`](../src/ControleFinanceiro.Agente/CLAUDE.md) e são conferidas pelo `AgenteArquiteturaTests` e pelo `SaidaModeloArquiteturaTests`.

O motivo da sugestão é texto do modelo e pode citar o que ele leu (o nome do beneficiário, o valor): ele sai só no stdout local, nunca volta à API, e a saída do agente sobre dados reais não entra em issue, PR nem commit.
