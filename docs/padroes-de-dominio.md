# Padrões de domínio

Como modelar no `src/ControleFinanceiro.Domain`. Vale para toda feature nova e para toda mudança num agregado. O [modelo de domínio](modelo-de-dominio.md) retrata o que existe; este guia diz como o que vier deve ser feito. O `planejador` cita a seção que cada decisão do plano segue, e o `revisor-dominio` cobra.

Discordar de um padrão é motivo para conversar, não para contorná-lo no código. Cada regra cita um exemplo do repositório: leia o exemplo antes de seguir a regra.

**Invariante vale sempre.** Uma invariante do domínio é verdadeira o tempo todo, e o domínio a mantém: o código não a supõe na leitura, e a operação que a quebraria é recusada. Quem a mantém é o objeto que ela envolve: o value object ou o agregado, quando ela depende só dele ([§1](#1-fronteiras-do-agregado), [§7](#7-value-objects-e-ids)); a factory ou o serviço de domínio, quando ela cruza agregados ([§3](#3-regras-que-cruzam-agregados)).

## 1. Fronteiras do agregado

- A raiz é a única entrada do agregado. Entidade interna (`DescontoSalarial` no `Usuario`, `ParcelaDespesa` na `DespesaParcelada`) só é criada, alterada e lida pela raiz.
- **O agregado protege as próprias regras**: construtor privado, fábrica estática `Criar` que valida e devolve `Result<T>` quando pode falhar, setters privados e coleções expostas como `IReadOnlyList`. Regra de negócio não mora em endpoint, mapper nem repositório.
- Entre agregados, a referência é **pelo id da raiz**. Nenhum agregado guarda outra raiz, nem uma entidade de outro agregado, nem uma coleção delas. A `DespesaRecorrente` guarda o `IdCartao`, não o `Cartao`; a `TransacaoConta` guarda o `IdConta`, e a `TransacaoCartao`, o `IdCartao`.
- Um conceito que outro agregado precisa referenciar de fora é uma raiz, não uma entidade interna. Foi o motivo da #50: o `Cartao` e a `ContaBancaria` eram internos do `Usuario`, mas a `Transacao` e a `Importacao` já chegavam a eles de fora.
- Todo agregado que pertence a um usuário tem `IdUsuario` e implementa `IPertenceAoUsuario` (`Cartao`, `ContaBancaria`, `DespesaRecorrente`, `Despesa`, `Transacao`, `Importacao`, `Beneficiario`, `CategoriaDespesa`), mesmo quando o dono já é alcançável por outro id, como a conta ou o cartão da transação. Toda consulta dele fica restrita ao usuário atual (seção 8); sem a interface, o filtro some em silêncio, e o `PertenceAoUsuarioTests` é o que avisa. O `Usuario` é o dono e não a implementa.

## 2. Um tipo de agregado por transação

Um caso de uso altera agregados de um tipo só e grava com um `CommitAsync`. Ele pode ler agregados de outros tipos e criar um agregado novo a partir deles, como o cadastro de cartão, que lê os cartões do usuário e cria um.

Várias instâncias do mesmo tipo no mesmo caso de uso:

- **Criar várias é livre.** Nenhuma tem estado anterior para disputar, e a regra entre elas (unicidade) fica com a factory e o índice único (seção 3). Exemplo: a geração das despesas do mês a partir das recorrentes.
- **Alterar várias é permitido quando cada alteração é independente:** a mesma operação aplicada a cada instância, e cada uma fica correta sozinha, mesmo que as outras não mudem. Exemplos: marcar várias despesas como pagas de uma vez, e a conciliação das parcelas, que liga cada transação à sua parcela e só lê as transações.
- **Alterar instâncias que dependem umas das outras pede justificativa no plano.** Se a operação só fica correta com as duas mudanças juntas, como tirar um alias de um beneficiário e pôr em outro, existe uma regra entre as instâncias que nenhuma delas protege sozinha. Antes de aceitar, tente nesta ordem:
  1. modelar a operação alterando uma instância só. Exemplo: mesclar um beneficiário em outro grava no mesclado o id do destino, e os aliases do mesclado passam a ser lidos como do destino, sem mover nada;
  2. ver se a regra pede um agregado que contenha as instâncias, ou se a segunda pode mudar depois, por evento (seção 6);
  3. se nada disso servir, aceitar a exceção e registrar o motivo no plano.

  A regra que envolve as instâncias segue a seção 3: mora num método do agregado que recebe a outra instância do mesmo tipo, ou numa factory quando depende de mais que as duas.

O motivo de vigiar o último caso não é desempenho (o sistema tem um usuário e um banco só), e sim o lugar da regra: uma invariante entre instâncias que só o caso de uso conhece se perde no próximo caso de uso que mexer nelas.

Precisar alterar agregados de dois tipos no mesmo caso de uso é sinal de que o efeito sobre o segundo tipo é um evento de domínio (seção 6), ou de que a fronteira está errada. Pare e discuta no plano antes de escrever código.

**Exceção: criar vários agregados novos nascidos do mesmo fato.** Um caso de uso que só cria agregados, sem alterar nenhum que já existe, pode gravá-los num `CommitAsync` só. É a importação de um extrato: as transações e a `ImportacaoExtrato` nascem do mesmo extrato e são gravadas juntas, para o extrato entrar inteiro ou não entrar. Criar não disputa estado com outra requisição; a unicidade fica com o índice único (seção 3).

## 3. Regras que cruzam agregados

Uma regra que depende de mais de um agregado, como "um cartão por banco e final em cada usuário", não mora em nenhum dos agregados nem no endpoint. Ela mora numa **factory ou serviço de domínio puro**, em `Domain/Services/`. Puro quer dizer que ele lida só com agregados e value objects, sem infraestrutura; não precisa ser estático:

- Recebe os agregados e as listas de que precisa. Devolve `Result` quando há falha prevista; sem ela, pode devolver o que produziu ou alterar o único agregado que recebe para alterar, como o `AlteracaoCategoriaDespesaService`. É síncrona, não recebe porta e se testa sem mock. Exemplos: `ContaBancariaFactory`, `DespesaRecorrenteFactory`, `ImportacaoFactory`, `LoteTransacoesContaFactory` e `LoteTransacoesCartaoFactory`.
- Quem chama (o caso de uso, hoje o endpoint) carrega os dados pelos repositórios e passa à factory.
- Uma lista que traz item de outro usuário, ou um agregado de outro usuário, é bug de quem chama, não falha prevista: lança `ArgumentException`, pela `ConferirDono` (`Usuarios/PertenceAoUsuarioExtensions.cs`), e não por uma comparação à mão. O mesmo vale para um argumento que contradiz o estado já conferido, como o cartão errado no `GeracaoDespesasDoMesService.GerarComPagamentoAdiado`.
- Quando só a factory consegue garantir a regra, o `Criar` do agregado é `internal`, e ela é a única entrada. Os testes passam pela factory, sem `InternalsVisibleTo`, e o AutoFixture ganha um generator que a chama (`CartaoGenerator`, pela `CartoesUsuario`). Exemplos: `Cartao.Criar`, `ContaBancaria.Criar`, `DespesaRecorrente.Criar`, `DespesaParcelada.Criar`, `ImportacaoExtrato.Registrar`, `ImportacaoFatura.Registrar`, `TransacaoConta.Criar` e `TransacaoCartao.Criar`.
- **A regra entre agregados do mesmo tipo mora numa coleção de primeira classe**, quando todos os do usuário entram nela: um tipo do domínio na pasta do agregado, que o repositório devolve no `ListarAsync` e que confere o dono e a regra uma vez, no construtor. Quem precisa deles recebe a coleção, e não uma lista solta, sem repetir o `ConferirDono`. Exemplo: a `CartoesUsuario`, com um cartão por banco e final e um só principal por banco, que cria o cartão e troca o papel dele.
- **O código segue o que o domínio limita.** Quando uma regra limita algo a um (uma instância, um vigente, um ativo), quem o busca diz isso no tipo do resultado, um `Maybe` (`TryFirst`), e não percorre uma coleção que sugere vários (`CartoesUsuario.ObterPrincipal`).
- **Um agregado não recebe agregado de outro tipo nos próprios métodos.** A regra que precisa dos dois vai para a factory, que passa ao agregado só o id. A `DespesaRecorrente.Criar` recebe o `IdCartao`; a `DespesaRecorrenteFactory` recebe o `Cartao` e confere que ele é do usuário. Receber uma instância do mesmo tipo é aceito, como a `ImportacaoExtrato.PeriodoNaoImportado`, que lê a importação anterior da mesma conta.
- Um parâmetro que às vezes é ignorado esconde a regra: prefira uma sobrecarga por caso, com o nome do caso (`GerarComPagamentoImediato` e `GerarComPagamentoAdiado`).

**A lógica desce até a camada mais funda em que cabe.** Em todo código, de qualquer camada, considere o lugar da lógica nesta ordem: value object, entidade, agregado, serviço de domínio e só então app service. Em cada degrau há duas saídas: um tipo que já existe, ou um conceito que a lógica revela e que o domínio ainda não expressa (os campos que ela sempre pergunta juntos, uma regra sem dono, um ciclo de vida próprio), criado nesse degrau. Só desça ao degrau seguinte quando nenhuma das duas couber. Encaixar a lógica num tipo existente que não é dono dela, ou levá-la ao serviço por falta de um tipo, é o mesmo erro de deixá-la no app service. A ordem é para considerar, e não para forçar: confira se a lógica cabe de fato no lugar mais fundo. A que depende de carregar dados, de uma porta ou da transação fica no app service, e levá-la ao domínio também é erro. O serviço de domínio é o caso mais comum dessa conferência, nos itens abaixo.

**O serviço de domínio só orquestra.** Ele fica com o que depende de mais de um agregado e pergunta o resto a quem tem os dados:

- Pergunta sobre um único agregado (condição sobre os campos dele, busca nas entidades internas, valor derivado) mora no agregado, ou na entidade interna ou no value object dele.
- Conceito composto usado como chave vira tipo com nome.
- Algoritmo longo vai para um tipo próprio, que o serviço chama.

Sinais de que a lógica está no lugar errado, para conferir em cada método do serviço e em qualquer tipo que pergunte vários campos de outro objeto:

- encadeamento que atravessa o agregado, como `d.Parcelas.First(p => p.Numero == n).Pagamento.Valor`;
- condição com vários campos de um só objeto, entidade ou value object, como `t.EhSaida && t.Parcela != null`, ou `historico.Contem(escolhido.Inicio) && historico.Contem(escolhido.Fim)`, que virou `historico.Contem(escolhido)`;
- tupla em `GroupBy`, como `GroupBy(t => (t.Descricao, t.Parcela.Total))`;
- o mesmo cálculo repetido em dois serviços (veja o parágrafo seguinte).

**Operação repetida pode ser operação de domínio sem nome.** A mesma condição ou o mesmo cálculo feito em mais de um lugar é um indicador de uma operação do domínio que não está expressa: quando é, declarada no tipo dono dos dados, com nome, ela simplifica quem a usa (`Cartao.EhPrincipal`).

Exemplo: a conciliação das parcelas da fatura (#116). O serviço confere o dono das listas, separa as candidatas, agrupa e vincula; se a transação é parcela paga no cartão e se a despesa é daquela compra são perguntas à transação e à despesa parcelada, a chave da compra é um tipo com nome e o emparelhamento é um tipo próprio. Um análogo que ainda concentra essa lógica não é motivo para repeti-la.

**Cada serviço tem uma responsabilidade só**, de qualquer camada: cada motivo diferente para ele mudar é uma responsabilidade, e o serviço que junta mais de uma vira um serviço por responsabilidade. Na #186, o serviço da importação para o modelo recebia a entrada, aplicava o extrato, aplicava a fatura e gravava a confirmação: virou um serviço para o extrato, um para a fatura e um para a confirmação, que os dois usam.

Concorrência: a unicidade que o domínio garante tem no banco uma rede de última defesa (índice único ou constraint), para duas requisições ao mesmo tempo; ela não é a fonte da regra. Duas requisições ao mesmo tempo dão 500 na segunda, e isso é aceito até haver motivo para tratar. A exceção é a `DespesaRecorrente` repetida (mesmo beneficiário e mesma descrição, sem contar caixa, acentos e espaços repetidos): só a factory a recusa, sem índice, e duas requisições ao mesmo tempo podem gravar as duas. O mesmo vale para a `DespesaParcelada` da mesma compra, recusada só pela `DespesaParceladaFactory`, porque compras gêmeas têm a mesma chave e o total de parcelas não é coluna, e para a fatura importada com outro vencimento no mesmo mês, recusada só pela `ImportacaoFactory`, porque a regra depende do ciclo atual dos cartões.

A cobrança tem um índice único por tabela (`despesas` e `parcelas_despesa`), e não um só entre as duas. Eles bastam porque os conjuntos são disjuntos: compra com parcela só cobra parcela, e compra sem parcela só cobra despesa adiada, então o mesmo id não aparece nas duas tabelas por um caminho válido. O pagamento tem um índice único parcial só na despesa simples, porque um pagamento de fatura paga várias despesas. Quem recusa a transação já usada é o `VinculoTransacaoService`.

## 4. Repositórios

- Um repositório por raiz, com a porta no Domain, na pasta do agregado (`Cartoes/ICartaoRepository.cs`) e o adaptador na Persistence (`Cartoes/CartaoRepository.cs`).
- O repositório **recebe e devolve o agregado inteiro**: para adicionar (`AdicionarAsync`), para obter e alterar (`ObterAsync`, seguido do `CommitAsync` do `IUnitOfWork`) e para listar os do usuário atual (`ListarAsync`). O agregado vem com todas as coleções (`AutoInclude`).
- A porta de agregado do usuário **não recebe o `IdUsuario`**: quem é o usuário atual vem do `IUsuarioAtual`, pelo filtro do `DbContext`. O item de outro usuário é "não encontrado", como o que não existe. O `IUsuarioRepository` segue com `ObterPorIdAsync`, porque o `Usuario` fica fora do filtro.
- O repositório de agregado não devolve DTO, projeção, contagem nem existência. Uma consulta que não é "me dê o agregado", como uma contagem ou um relatório, vai para:
  - um **serviço de domínio não puro** com uma porta de consulta própria, quando a resposta alimenta uma regra de domínio;
  - ou um **serviço de aplicação**, na Application, quando a resposta é só para quem chama (tela, MCP, relatório).
- Um agregado sem caso de uso não ganha repositório antes da hora.

## 5. Falhas

Falha prevista é `Result`; exceção fica para erro de sistema e para bug de quem chama. O domínio decide a forma do erro pela linguagem do negócio, não por quem o consome:

- **Erro tipado** (`Result<T, Erro>`) para cada falha que é uma situação de negócio com nome próprio (o cartão já cadastrado, a conta de outro tipo), com ou sem dados. Cada uma é um tipo derivado do `Erro`, na pasta do agregado, com igualdade pelo código. Exemplos: `ErroCartaoJaCadastrado` e `ErroContaDeOutroTipo` (com o `TipoExistente`).
  - Erro sem parâmetros é uma instância única (`ErroOrigemNaoPertenceAoUsuario.Instancia`); com parâmetros, nasce com `new` a cada falha.
  - O construtor é `internal`: só o domínio cria o erro.
  - Quem chama compara pelo tipo (`erro is ErroCartaoJaCadastrado`), nunca pelo `Codigo` ou pela `Descricao`.
- **Filtro ou falha: quem escolheu a entidade decide.** Quando o serviço percorre um conjunto e a entidade só diz se a operação vale para ela (pagar as despesas do mês que a fatura cobrou), "não vale" é filtro: a entidade devolve `bool` ou `Maybe`, e o erro do conjunto (`ErroFaturaSemCobrancaPendente`) é do serviço. Quando quem chama já escolheu a entidade e pede a operação para ela (desfazer o que esta transação pagou), "não deu" é falha dela: a entidade devolve `UnitResult<Erro>` com o motivo, e o serviço só o repassa, sem escrever erro próprio. O serviço só cria o erro quando não há entidade a quem perguntar, como numa lista vazia. Exemplos: `IDespesaDoCartao.PagarFatura` (filtro) e `DesfazerPagamento`/`DesfazerCobranca` (falha).
- **Afirmação ou conferência.** Método que devolve `bool` é uma afirmação, com nome de afirmação (`EhDaMesmaFaturaQue`, `PossuiBancoESufixo`). A conferência que tem mensagem de falha devolve `Result` com a mensagem, e não um `bool` com a mensagem numa constante à parte: o `Cartao.ConferirVencimento` devolve `Result` com o aviso do ciclo, como o `Fatura.ConferirPagamentoAnterior`. Na #185, um `bool ConfereVencimento` com a constante `AvisoVencimentoForaCiclo` foi trocado por isso.
- **Mensagem em texto** (`Result<T>`) para valor que não pertence ao conceito, como a validação de um value object: todas essas falhas são a mesma situação, entrada inválida.

As camadas de fora reagem aos tipos (o endpoint mapeia cada um para um status num `switch` só, como no `AdicionarCartaoEndpoint`), mas não são motivo para criá-los nem para removê-los. O tipo nasce quando a situação de negócio aparece, não antes.

## 6. Efeito colateral em outro agregado

Quando alterar um agregado precisa mudar outro de tipo diferente (a seção 2 proíbe fazer os dois no mesmo caso de uso), o efeito vai por **evento de domínio**: o primeiro agregado registra que algo aconteceu, e um tratador altera o segundo, depois, na sua própria transação. A consistência entre os dois é eventual.

O mecanismo nasceu na #160, com a conciliação das parcelas depois de cada fatura importada:

- **A raiz registra o evento.** A `AggregateRoot<TId>` guarda a lista (`Eventos`), e o método que muda o estado chama o `RegistrarEvento`, como o `ImportacaoFatura.Registrar`, que registra o `FaturaCartaoImportadaEvent`. A Persistence lê a lista pelo `IAggregateRoot`, sem conhecer o tipo do id, e o `LimparEventos` fica explícito na interface, fora da API pública da raiz.
- **O commit grava o evento no outbox.** O `EntityFrameworkUnitOfWork.CommitAsync` junta os eventos das raízes do `ChangeTracker`, grava uma `MensagemOutbox` por evento na tabela `mensagens_outbox`, na mesma transação dos agregados, e limpa os eventos antes do `SaveChanges`, para um commit repetido não gravar a mesma mensagem de novo. O evento que não chega ao `CommitAsync` (a prévia, a importação que falha) não é gravado. O conteúdo é o JSON do evento, e o tipo, o nome estável que o evento declara no `DomainEventNameAttribute` (`[DomainEventName("fatura-cartao-importada")]`), e não o da classe: renomear o evento não deixa sem tipo as mensagens já gravadas. O nome declarado nunca muda, e o evento gravado só ganha campos; mudança incompatível pede evento novo ou o outbox drenado antes do deploy.
- **Um processo à parte trata a mensagem depois** (o `ControleFinanceiro.Worker`), na transação do tratador, e a marca como processada no mesmo commit, para que um tratador nunca veja estado que não foi gravado e um evento não se perca. Um broker (RabbitMQ, Kafka ou parecido) só entra quando houver outro sistema para consumir os eventos.

O evento é um fato: um `sealed record` sem invariante nem derivação, com o nome no particípio e o sufixo `Event` (`FaturaCartaoImportadaEvent`), na pasta `Eventos/` do agregado que o registra, com os dados do fato que o tratador precisa, e outro agregado referenciado pelo id da raiz (seção 1). O evento de um agregado do usuário implementa o `IPertenceAoUsuario`, para o tratador saber de quem é. O `NomesCamadaTests` confere o sufixo e que cada evento declara um nome estável só dele.

O tratador mora na Application, em `<Area>/Eventos/`, com o sufixo `EventHandler`, e altera agregados de um tipo só, como qualquer caso de uso (seção 2). Ele é achado pela DI pelo tipo do evento, sem `switch`: evento novo é a classe do evento e a do tratador.

## 7. Value objects e ids

- **Primitivo com regra vira value object.** Dinheiro é `Reais` (com sinal) ou `ReaisPositivo`, nunca um primitivo (`decimal`, `double`); um `decimal` que não é dinheiro, como um percentual ou uma taxa, segue a regra de qualquer primitivo. O mesmo vale para todo primitivo com formato, faixa, obrigatoriedade ou unidade: o value object valida no `Criar`, que devolve `Result<T>` (`SufixoCartao`, `DiaVencimentoCartao`, `TextoObrigatorio`). O validator do endpoint pode repetir a regra para responder 400, mas chamando o `Criar` (`MustBeValueObject`). Para somar dinheiro, use o `Sum` da `ReaisExtensions`, que devolve `ReaisPositivo`, sem passar por `decimal` para voltar ao value object. Quem recebe esse valor recebe o value object, e não o primitivo: o tipo garante a regra, e o método nem precisa conferi-la nem aceita o que ela recusaria.
- **A forma do tipo vem do conceito, não de onde ele nasce.** Todo tipo novo no Domain passa pelas perguntas abaixo, em ordem, e a primeira que responder "sim" decide. Isso vale também para o tipo que nasce como retorno de um serviço: ser devolvido por um método não o torna um `record`.
  1. Tem identidade que continua a mesma enquanto os atributos mudam? É **entidade**: raiz quando é carregada e gravada sozinha ou referenciada de fora, interna quando só a raiz a alcança (seção 1).
  2. É um conjunto fechado de casos conhecidos? É **SmartEnum** (`FormaPagamento`, `StatusPagamento`).
  3. É uma ideia que o negócio nomeia (aparece no produto, na issue ou na fala do dono) e se compara pelo valor? É **value object**, mesmo sem `Criar` que falhe. Ele declara as invariantes no tipo (`ReaisPositivo` onde o valor não pode ser negativo, construtor `internal` quando só um serviço o monta certo) e as derivações como membros (`BalancoMensal.SaldoPrevisto`). O primitivo com regra, do item anterior, é o caso mais simples.
  4. É só o relato do que uma chamada fez, sem sentido fora dela? É um **`record`** simples, com o nome da operação (`ConciliacaoParcelas`, que conta as transações vinculadas e as que ficaram sem parcela).

  O sinal de forma errada é um tipo com nome de conceito do produto modelado como `record` "de retorno", como primitivo ou como tupla. Na dúvida entre o value object e o `record`, pergunte se alguém falaria do conceito sem citar a operação que o produziu: do balanço do mês, sim; das 3 transações vinculadas na última conciliação, não.
- **O tipo garante o que todo leitor conferiria.** Uma condição que quem usa o objeto teria de conferir antes de cada uso (um campo que pode faltar, um estado que muda o que vale fazer) fica garantida pelo tipo, que diz o que se pode ou não fazer com o objeto: a conferência acontece uma vez, onde o objeto nasce, e não a cada leitura. Um possível sinal é o campo anulável que quase todo leitor confere antes de usar: ou ele é obrigatório desde a criação, ou a ausência é um estado do domínio, com tipo próprio (a variante do item seguinte). Um valor padrão só resolve quando o próprio domínio tem um que faça sentido, como o ciclo padrão do `Cartao`, com a origem dizendo de onde ele veio.
- **Variante fechada com membros próprios vira herança, e não um par de anuláveis.** Quando um conceito tem variantes conhecidas e algum membro só vale para uma delas, cada variante é uma filha `sealed` de uma base abstrata: a base guarda o que é comum, e a filha, o que é dela, sem nulo. Dois campos anuláveis com a regra "só um preenchido", ou um campo de tipo ao lado de membros que só valem para um valor dele, escondem a variante e obrigam quem lê a conferir de novo. Exemplos: a `Despesa` (`DespesaSimples`, `DespesaAdiada` e `DespesaParcelada`), o `Lancamento` (`LancamentoConta` e `LancamentoCartao`, que só ele tem parcela), a `Importacao` (`ImportacaoExtrato`, com o `IdConta`, e `ImportacaoFatura`, com o `IdCartao` e o `Vencimento`) e a `Transacao` (`TransacaoConta` e `TransacaoCartao`, que só ela tem parcela e mês da fatura). O membro que todas têm, com regra diferente, é abstrato na base (`Transacao.TextoBeneficiario`), e o value object com variantes declara na base os componentes de igualdade que cada filha acrescenta (`Lancamento.ComponentesIgualdadeOrigem`).
  - **Quem já trabalha com uma variante recebe a filha**, e o tipo dispensa a conferência: a `ConciliacaoParcelasService` recebe `TransacaoCartao`, e a `ConferenciaSomaPeriodo`, `TransacaoConta`.
  - **A fronteira resolve pelo tipo.** O serviço que recebe o id de fora carrega a base e decide com `switch` nas filhas, com `_ => throw` para a filha sem regra, que é bug: o `VinculoTransacaoService.Vincular` e o `DespesaRepositoryExtensions.ObterQueUsaAsync`. A filha que não serve para a operação é falha prevista (`ErroOrigemIncompativelComDespesa`), e não exceção.
- **Quem define o comportamento é o domínio, e as outras camadas leem a definição.** Quando um SmartEnum, um value object ou uma entidade diz qual comportamento seguir, a Application, a API e o MCP decidem a partir dessa definição, e não a repetem. A repetição costuma aparecer como um método por caso que quem chama precisa escolher, e que depois confere se a escolha bate com o domínio, ou como uma lista montada à mão com os mesmos casos: a regra fica em dois lugares, que podem sair de sincronia. Na #186, cada ferramenta do MCP de importação por arquivo chamava o método do tipo de entrada do seu layout, e cada método conferia se o layout era do grupo dele; ficou um método só, que escolhia a leitura do parâmetro pelos grupos do SmartEnum das fontes.
- **Value object não guarda agregado.** Como entre agregados, ele referencia a raiz só pelo id: com a instância, quem o recebe alcança o agregado inteiro, e a igualdade passa a depender de um campo escolhido dele. Quem precisa dos dados do agregado o busca pelo id nos que já carregou. Na #153, o `CandidatoPagamentoFatura` nasceu com a `Transacao Saida`, copiando o `PagamentoFatura`, e passou ao `IdTransacao IdSaida`: o `PagamentoFatura` guarda as despesas porque é o relato da chamada (item 4 acima), e não um value object.
- **Value object que guarda um valor só é `SimpleValueObject<T>`**, com um `explicit operator` do primitivo para o value object (`(SufixoCartao)"1234"`), que chama o `Criar`: o `.Value` do `Result` quando ele pode falhar, ou o próprio resultado quando não falha. A volta para o primitivo já é implícita, declarada no `SimpleValueObject<T>`. Ficam de fora a base abstrata (`DiaValidoEmTodoMes`) e o value object que já tem conversão implícita (`Reais`); o `ConversaoExplicitaTests` confere. Quando usar o cast e quando o `Criar` está no `src/CLAUDE.md`. A fábrica com nome só entra quando há mais de um jeito de chegar ao valor: o `VencimentoFatura` guarda a data, que vem exata da fatura importada (`Criar`) ou projetada pelo dia do cartão (`Projetado`). Na #185, ele começou com o mês e o dia em propriedades e um construtor de cada jeito, e passou a `SimpleValueObject<DateOnly>` quando só a data importava.
- **Value object de mais de um campo não usa operador de tupla.** O construtor é privado e não valida, e o `Criar` faz toda a validação e devolve o `Result`. O valor sabidamente válido, como o de um teste ou o que o próprio código calculou, vem por `Criar(...).Value` (`Periodo.Criar(inicio, fim).Value`), sem fábrica nomeada só para isso.
- **A regra aparece no código, e não só no comentário.** Cada condição de uma regra de negócio, mesmo a de um campo só, vira um membro com nome no tipo dono do dado, e o método que a aplica se lê como a frase da regra. O `Fatura.ConferirVencimento` confere que a compra à vista é anterior ao vencimento (`CompraAVistaAntesVencimento`) e que a parcela vence nesta fatura (`ParcelaVenceNestaFatura`), com o primeiro mês possível no `LancamentoCartao.PrimeiroMesVencimentoPossivel` e as parcelas anteriores na `Parcela.QuantidadeParcelasAnteriores`. Na #185, a primeira versão fazia a conta com `ano * 12 + mês` num método privado, e só o `<summary>` explicava a regra.
- O value object mora **na pasta do agregado dono**, mesmo quando outro agregado o usa; esse outro passa a referenciar o namespace do dono. `Shared/ValueObjects` fica só com os conceitos sem dono, usados por vários agregados (`Reais`, `TextoObrigatorio`, `Banco`, `MesReferencia`).
- `Shared` não depende de pasta de agregado. Se um tipo de `Shared` precisa aceitar value objects de agregados diferentes, ele recebe uma base comum em `Shared`, como o `DiaValidoEmTodoMes` do `MesReferencia.NoDia`.
- Ids são structs Vogen sobre `Guid`, gerados no domínio com `FromNewVersion7Guid`, com conversor EF registrado. Todo id na API pública do domínio é o tipo Vogen, nunca um primitivo (o CF0015 confere pelo nome).

## 8. Persistência dos limites

- O mapeamento fica em `IEntityTypeConfiguration` na Persistence, na pasta do agregado (`Cartoes/CartaoConfiguration.cs`). O domínio não conhece EF.
- A FK entre agregados é declarada **sem navegação**: `HasOne<Usuario>().WithMany().HasForeignKey(c => c.IdUsuario)`, com o `IdUsuario` como propriedade real do agregado. Navegação de coleção só para entidades internas, sempre com `AutoInclude` (o `AgregadoCarregadoInteiroTests` confere).
- Toda raiz que implementa `IPertenceAoUsuario` ganha, no `ControleFinanceiroDbContext`, o filtro global nomeado `FiltroUsuario` (`IdUsuario == usuário atual`), montado num laço sobre o modelo: agregado novo mapeado já chega filtrado, sem tocar no `DbContext`. O repositório não repete o `Where` por usuário. Só a leitura de volta dos testes de integração usa `IgnoreQueryFilters`, porque roda fora de requisição e confere a tabela inteira.
- **Herança é uma tabela só (TPH)**, com o tipo na coluna `tipo`. Os valores ficam em constantes `internal const` na configuração da base (`TransacaoConfiguration.TipoConta` e `TipoCartao`), usadas no `HasDiscriminator` e nos CHECKs, que amarram cada coluna de uma filha ao `tipo` dela (`CK_transacoes_origem`). A coluna de uma filha só aceita nulo por causa do TPH, então um CHECK exige que ela venha preenchida nas linhas da filha (`CK_transacoes_mes_vencimento_fatura`). A FK que só uma filha tem fica na configuração dela, com `HasOne<T>()` sem navegação, como o `IdConta` no `TransacaoContaConfiguration`.
- **Repositório por filha, e o da base só para o que mistura os tipos.** A filha que um caso de uso adiciona ou lista sozinha ganha a própria porta, cujo adaptador consulta o `DbSet` da base com `OfType<>` (`ITransacaoContaRepository`, `ITransacaoCartaoRepository`, `IImportacaoExtratoRepository`, `IImportacaoFaturaRepository`), guardado num campo para não se repetir em cada consulta, como no `TransacaoCartaoRepository` e no `ImportacaoFaturaRepository` (`_transacoesCartao = _dbSet.OfType<TransacaoCartao>()`). A porta da base fica com o que devolve as duas, como obter pelo id que chega de fora (`ITransacaoRepository.ObterAsync`). A filha com uma ou duas consultas só dela não justifica uma porta: o método fica na base e devolve a filha (`IDespesaRepository.ListarParceladasAsync`), até a filha acumular consultas próprias. O que as filhas repetem fica num tipo da Persistence, como a deduplicação no `TransacoesNovas`.
- Cascade entre agregados é exceção: só quando o filho não faz sentido sem o pai e não existe exclusão que dependa de regra (hoje, cartões de um usuário que não pode ser excluído).

## 9. Checklist para o plano

Responda no plano, para cada conceito novo ou alterado:

1. É raiz ou entidade interna? Algum outro agregado vai referenciá-lo? (seção 1)
2. Que ids ele guarda de outros agregados? (seção 1)
3. Que regra depende de mais de um agregado, e em que factory ou serviço ela mora? O `Criar` precisa ser `internal`? (seção 3)
4. Que caso de uso altera agregados de mais de um tipo? Se algum, qual evento substitui a alteração do segundo tipo? (seções 2 e 6)
5. Que repositório o caso de uso usa, e que consulta não é "me dê o agregado"? (seção 4)
6. Que falhas são situações de negócio com nome próprio, e quais são entrada inválida? Todas devolvem `Result`, e não exceção? (seção 5)
7. Que forma tem cada tipo novo do Domain, inclusive o que só é devolvido por um serviço? Responda numa tabela "Tipo | Forma | Por quê", com a forma escolhida pelas perguntas da seção 7 (entidade, SmartEnum, value object ou `record`) e a pasta. Que primitivos com regra viram value object, e o dinheiro é `Reais` ou `ReaisPositivo`? (seção 7)
8. Como fica a FK entre os agregados? (seção 8)
9. Para cada método privado do serviço planejado: ele lê dados de um agregado só? Se lê, por que não mora lá? (seção 3)
10. O conceito tem variantes com membros que só valem para uma? Que filhas ele ganha, quem recebe a filha e quem resolve o tipo com `switch`? (seções 7 e 8)
11. Que lógica nova revela um conceito que o domínio ainda não expressa, e em que degrau ele nasce? (seção 3)
12. Que termo o código já usa para cada conceito e operação novos, inclusive os que a issue nomeia de outro jeito? Ele continua o melhor com o conceito novo ao lado, ou é ele que deve mudar? ("Um termo por conceito", no [src/CLAUDE.md](../src/CLAUDE.md#nomes))
