# Testes com AutoFixture

O AutoFixture existe aqui para uma coisa: **dar ao teste um objeto válido sem que ele precise saber os valores de dentro.** Um teste do cadastro de cartão precisa de um `Usuario` cadastrado, mas não liga para o nome nem para a renda. Se o teste montasse o usuário à mão, um `"Maria"` e um `5000m` apareceriam no código como se importassem para o resultado.

Por isso, a regra é: **o que o teste não verifica, o AutoFixture gera; o que ele verifica, o teste declara.** Declarar não é fixar: o valor gerado que o teste lê no assert, como o parâmetro ou a propriedade do cenário, já está declarado. O literal fica para o valor que é a própria regra, como um limite ou o texto de uma mensagem.

## Como um objeto válido nasce

Os value objects só existem válidos (`SufixoCartao.Criar` falha para algo que não sejam 4 dígitos, `DiaVencimentoCartao.Criar` falha fora de 1 a 31). O AutoFixture, sozinho, não conhece essas regras: geraria `"a3f9…"` para o sufixo e `173` para o dia. As customizações em `tests/ControleFinanceiro.Tests.Shared/AutoFixture/Customizations/Domain/` ensinam a regra a ele, uma por value object, e o `DomainFixture` reúne todas.

Value object novo com regra pede customização nova no `DomainFixture`. Sem ela, qualquer teste que peça o tipo, ou uma entidade que o contenha, quebra com a exceção do `Criar`.

Entidade cujo `Criar` devolve `Result<T>` também precisa de ajuda, porque o AutoFixture só usa sozinho um método de fábrica que devolva o próprio tipo. O `DespesaRecorrenteGenerator` é o modelo: um `ISpecimenBuilder` que pede cada argumento ao contexto, chama a `DespesaRecorrenteFactory` e devolve o `.Value`. Como os argumentos vêm do contexto, um `[Frozen]` ou um `fixture.Inject` no teste chega até a entidade.

**Arquivo novo do `Tests.Shared` vai para a pasta da área do tipo que ele monta**, com o nome da área no Domain: a customização em `AutoFixture/Customizations/Domain/<Area>/`, o generator em `AutoFixture/SpecimenBuilders/Domain/<Area>/` e o helper em `<Area>/`, na raiz do projeto. `Shared/` é só para o tipo do `Domain/Shared` e para o tipo de teste que embrulha um deles, como o `CnpjNumerico`. Na raiz de `Customizations/` e de `SpecimenBuilders/` fica o que não monta um tipo do domínio: o que serve a qualquer tipo, o que gera um tipo do .NET e a customização opt-in que só muda o cenário, como a `UsuarioUnicoCustomization`. O atributo vai em `AutoFixture/Attributes/`. O helper que não é de uma área do Domain fica numa pasta com o nome do assunto, como `Documentos/`, `OpenFinance/` e `Observabilidade/`.

### Peça o objeto ao AutoFixture, não o monte no teste

Antes de escrever `new` ou chamar um método de fábrica no corpo do teste, veja se o objeto pode vir como parâmetro. Se o AutoFixture ainda não sabe criá-lo e é provável que outros testes peçam o mesmo tipo, **crie a customização** em vez de montá-lo no teste. Num caso isolado, montar o objeto no teste ainda é melhor que uma customização que só ele usa. Os exemplos abaixo são tipos que vários testes pedem:

- `IdentidadeLancamentoCustomization` registra `(string identificador) => IdentidadeLancamento.Composta(identificador).Value`. Assim, o teste pede `IdentidadeLancamento identidade`, em vez de pedir uma `string identificador` que só serviria para chamar o `Composta`.
- `ImportacaoExtratoGenerator` monta a importação pela `ImportacaoFactory`, a partir de uma `ContaBancaria` do contexto. Com `[Frozen] ContaBancaria conta`, a `ImportacaoExtrato importacao` do mesmo teste é dessa conta, sem `ImportacaoFactory.Registrar(conta, ...)` no corpo. O `ImportacaoFaturaGenerator` faz o mesmo com o `[Frozen] Cartao`.
- `LancamentoGenerator` monta o `LancamentoConta` e o `LancamentoCartao`, e não o `Lancamento` abstrato: o teste pede a filha da origem que o caso usa. O mesmo vale para toda base abstrata, que não ganha relay para uma filha escolhida.
- `[Frozen] Banco banco` e `[Frozen] SufixoConta sufixo` fazem duas `ContaBancaria` pedidas como parâmetro terem o mesmo banco e o mesmo sufixo, em vez de duas chamadas à `ContasUsuario.Criar` no corpo do teste.

**Valor com uma restrição a mais pede um tipo que a represente.** Quando nem todo valor gerado do tipo serve, o mais comum é faltar uma abstração: em vez de gerar um valor e conferir se ele atende, crie ou use o tipo que só existe com a restrição, no domínio, se ela for um conceito dele, ou nos testes. Quem precisa de um CPF pede um `Cpf`, e não um `Documento` a conferir, e o teste que precisa de um CNPJ só de dígitos pede o `CnpjNumerico`. Quando um tipo novo não se justifica, gere os valores pelo `Generator<T>` do AutoFixture e fique com o primeiro que atende, em vez de escrever um laço próprio, como o `EmpresaGenerator` faz com o alias sem documento. Para vários valores sem restrição, basta pedir a coleção (`Cartao[] cartoes`).

O método testado é chamado no corpo do teste, mesmo quando um generator já o chama: o `Registrar` da `ImportacaoFactory` é chamado no teste dela, e não recebido pronto numa `ImportacaoFatura` do `ImportacaoFaturaGenerator`, que esconderia o que está sendo testado.

O teste monta o objeto à mão só quando todos os valores dele são o assunto do teste, como no texto canônico de um hash conhecido. Quando só alguns são, como em duas contas em bancos **diferentes**, ele declara esses e o resto continua gerado.

### Cada parâmetro precisa se justificar

Para cada parâmetro do teste, pergunte: **ele aparece no assert ou decide o cenário?** Se só serve para montar outro objeto, peça o objeto pronto e mude só o que o caso exige. Não vale só para o primeiro teste: a pergunta se repete a cada caso, porque um formato verboso se replica por toda a classe.

O exemplo abaixo é ilustrativo (`Conciliador` e `Lancamento` não são tipos do repositório). O caso é um lançamento que deve casar com uma despesa de mesma data e descrição. Pedir `data` e `descricao` para montar as duas pontas faz parecer que os valores importam, e obriga o teste a conhecer a criação da despesa:

```csharp
[Theory, DomainAutoData]
public void Casar_Quando_DataEDescricaoIguais_Deve_EncontrarDespesa(
    DateOnly data,
    TextoObrigatorio descricao,
    IdUsuario idUsuario,
    IdBeneficiario idBeneficiario,
    ReaisNaoNegativo valor,
    FormaPagamento formaPagamento)
{
    DespesaParcelada despesa = CriarDespesa(idUsuario, idBeneficiario, descricao, data, valor, formaPagamento);
    Lancamento lancamento = new(data, descricao);

    Conciliador.Casar(lancamento, [despesa]).Should().Be(despesa);
}
```

**Parta de uma entidade válida e derive dela.** O que importa é as duas pontas terem a mesma data e a mesma descrição, e isso se lê da despesa gerada:

```csharp
[Theory, DomainAutoData]
public void Casar_Quando_DataEDescricaoIguais_Deve_EncontrarDespesa(DespesaParcelada despesa)
{
    Lancamento lancamento = new(despesa.DataOcorrencia, despesa.Descricao);

    Conciliador.Casar(lancamento, [despesa]).Should().Be(despesa);
}
```

**"Os valores são o assunto" justifica declarar só esses valores, não montar o objeto inteiro.** No caso negativo, o assunto é a data diferente, e só ela aparece:

```csharp
Lancamento lancamento = new(despesa.DataOcorrencia.AddDays(1), despesa.Descricao);
```

Parâmetro lido pelo teste, inclusive `[Frozen]` lido no arrange ou no assert, passa no critério: ele decide o cenário ou é o que se verifica.

### Conta de mais de um passo vira variáveis com nome

Quando o arrange calcula um valor em mais de um passo, cada passo vai numa variável com nome, de preferência com o vocabulário do domínio. Na #185, a data da compra de uma parcela saía de uma expressão só, que recuava o vencimento pelos meses do cenário e pelas parcelas anteriores de uma vez, e passou a sair em dois passos, um recuo do vencimento ao primeiro mês possível e outro dele às parcelas anteriores:

```csharp
DateOnly noPrimeiroMesPossivel = modelo.Vencimento.Value.AddMonths(-mesesDepoisPrimeiroMesPossivel);
DateOnly dataCompra = noPrimeiroMesPossivel.AddMonths(-parcela.QuantidadeParcelasAnteriores);
```

Vale também para o valor de um passo só que o caso escolhe, como a data na ponta da janela: ele vai numa variável cujo nome diz a intenção (`ultimoDiaJanela`), em vez de ficar escrito na chamada do método testado.

### Sinais de que o teste precisa de outra montagem

Já decidido que o teste tem valor, o critério é a legibilidade: deve ser fácil entender o cenário e o que cada variável representa. Um AutoData privado declara só o cenário da classe, como congelar o usuário ou fixar a parcela. Um `Register` grande, com vários `fixture.Create<T>`, não deixa claro o que se quer representar. Três sinais pedem outra montagem:

- **`Register` que monta entidade do domínio pede um generator compartilhado** em `Tests.Shared`, como o `DespesaParceladaGenerator`: outros testes vão pedir a mesma entidade, e o `[Frozen]` chega até ela. Fica no atributo o `Register` curto que só escolhe a variante do cenário da classe, como o `CompraAutoDataAttribute` da `DespesaAdiadaFactoryTests`, que faz do `LancamentoCartao` pedido pelo teste a compra à vista padrão.
- **Helper que recebe e repassa os campos de um objeto pede um tipo.** `NovoLancamento(saida.Data, saida.Valor, saida.Identidade)` (ilustrativo) diz que esses campos andam juntos: eles viram um tipo de teste, montado pelo construtor, e o teste passa a pedir esse tipo. Se o tipo só monta cenários, ele fica nos testes, e não no domínio.
- **Mais de um `Register` num AutoData privado pede reavaliação.** Antes de seguir, veja se cada um deles não é um dos casos acima.

### Use o atributo mais simples que dê conta

`[DomainAutoData]` instancia e aplica todas as customizações do domínio a cada caso, e o `[ApiAutoData]` soma a elas os valores realistas, o `ExtratoDeTeste` e os requests. O teste da API que não pede nada disso desce para o `[DomainAutoData]`. Quando o teste não precisa de nenhuma customização, use o `[AutoData]` ou o `[InlineAutoData]` do `AutoFixture.Xunit2`, e o `[InlineData]` do xUnit quando nada for gerado.

Caso com `decimal` fracionário não vai no `[InlineData]`: o atributo só aceita `double`, e desde o .NET 11 a conversão para `decimal` é exata (15.345 chega como 15,34500000000000063...). Use `TheoryData` com literais `m` e `[MemberData]`, como em `ReaisTests`.

Os mesmos casos em mais de um teste da classe vão num `TheoryData` estático, lido pelo `[MemberData]`, e não em `[InlineData]` repetidos: o caso novo entra num lugar só, como em `AppsettingsHostsTests`.

O teste precisa do `DomainAutoData` quando pede value object com regra, id Vogen, SmartEnum, entidade, `decimal` com centavos ou `DateOnly`. O `DateOnly` entra na lista porque o AutoFixture puro gera um com dia e mês aleatórios, e o construtor estoura.

### Método interno se testa pela entrada pública

Não use `InternalsVisibleTo`. Um método `internal` está fechado porque só uma entrada pública pode chamá-lo, e é por ela que o teste passa, do mesmo jeito que a aplicação. O `TransacaoConta.Criar` é interno, então a cópia dos campos e o id v7 são testados pela `LoteTransacoesContaFactory`.

## Quando o teste precisa de um valor específico

Cinco caminhos, do mais geral para o mais local:

1. **Customização**: a regra vale para todo teste. É o caso do `DiaVencimentoCartaoCustomization`, que traz qualquer inteiro para 1–24. Use quando o valor gerado por padrão seria inválido.

   Value object de faixa curta (os dias do mês, o `MesReferencia`) também não se repete: a customização envolve o gerador num `DistinctSpecimenBuilder`, que sorteia de novo enquanto o valor estiver entre os últimos gerados no mesmo teste. Com isso, dois valores pedidos no mesmo teste, ou o de uma entidade do fixture e outro pedido à parte, saem sempre diferentes, como já acontece com um `int` ou uma `string`. O teste que precisa de um dia diferente do vencimento do cartão pede `Cartao cartao, DiaVencimentoCartao outroDia`, em vez de derivar o dia com a regra da faixa. A janela fica abaixo da quantidade de valores possíveis, para sempre sobrar um a sortear: 27 para os dias de 1 a 28, 23 para o vencimento do cartão, de 1 a 24, e 12 para o mês.
2. **AutoData privado da classe**: a regra vale para vários testes de uma classe só. A classe declara um atributo `private sealed` que herda do `DomainAutoDataAttribute` e recebe a configuração no construtor, como o `VinculoAutoDataAttribute` da `VinculoTransacaoServiceTests`, que congela o usuário e fixa a parcelada na parcela 3 de 10. Prefira esse atributo a um método auxiliar que pede valores ao `Fixture` para montar o objeto no corpo do teste.
3. **Anotação no parâmetro**: o teste restringe só a si mesmo.
   - `[Range(1, 12)] int mes`, como em `MesReferenciaTests`, quando qualquer valor de uma faixa serve.
   - `[Frozen] Usuario esperado` congela a instância: todo objeto que o fixture montar depois e dependa de um `Usuario` recebe esse mesmo. É assim que o teste do cadastro sabe o que esperar no banco.

   **O `[Frozen]` é o jeito padrão de fixar um valor**, e o parâmetro congelado é lido pelo teste, no arrange ou no assert. Em `ProjecaoDespesasRecorrentesServiceTests`, `[Frozen] DiaOcorrenciaRecorrente diaOcorrencia` faz a despesa recorrente que o fixture montar ocorrer nesse dia, e a data esperada sai de `diaOcorrencia`.
4. **Mutação do objeto devolvido**: o teste parte de um objeto válido e muda só o que importa, com `with` nos records.

   ```csharp
   requisicao with { RendaBruta = -0.01m }
   ```

   Fica explícito que o caso é "uma requisição válida, exceto a renda". É o caminho dos casos inválidos e das bordas.
5. **`fixture.Inject` no corpo do teste**: só quando o `[Frozen]` não expressa o caso. Peça `Fixture fixture` como parâmetro e injete antes do `fixture.Create<T>()`. São dois casos:
   - o teste precisa de um valor específico, que o parâmetro não escolhe: `fixture.Inject(FormaPagamento.Credito)`;
   - o valor depende de algo montado no próprio teste, que nenhum parâmetro produz.

   No exemplo, o `[Frozen] IdUsuario` faz o cartão e a despesa recorrente saírem do mesmo usuário, sem montar um `Usuario`. Só a forma de pagamento precisa do `Inject`:

   ```csharp
   [Theory, DomainAutoData]
   public void Criar_Quando_FormaPagamentoCredito_Deve_...([Frozen] IdUsuario idUsuario, [Frozen] Cartao cartao, Fixture fixture)
   {
       fixture.Inject(FormaPagamento.Credito);
       DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();
       ...
   ```

**Não contorne essas limitações.** Nada de atributo próprio que alimente o `[Frozen]` com `MemberData`, nem de parâmetro `[Frozen] T _` (ou `_1`) que só existe para congelar e nunca é lido: a assinatura do teste passa a esconder o que ele depende. Para variar poucos valores da mesma regra, use `[InlineDomainAutoData(...)]`.

**O resultado esperado não é parâmetro.** Quando os casos de uma `[Theory]` esperam resultados diferentes (`true` num, `false` noutro, ou listas diferentes), eles são cenários diferentes, e cada um vira um teste com o cenário no nome. Os casos de uma mesma `[Theory]` variam só a entrada que leva ao mesmo resultado. O parâmetro que escolhe como o teste monta ou chama o cenário, em vez de ser um valor da entrada, também separa cenários: um `bool` que inverte as listas vira dois testes, e o das listas invertidas diz isso no nome. Na #153, o `AceitaPagamentoEm` do `VencimentoFatura` tinha uma `[Theory]` com `bool esperado` e passou a ter duas: `AceitaPagamentoEm_Quando_DentroDaJanela_Deve_SerVerdadeiro`, com as duas pontas e o próprio vencimento, e `AceitaPagamentoEm_Quando_ForaDaJanela_Deve_SerFalso`, com um dia além de cada ponta.

Valor fixo direto no teste (`(TextoObrigatorio)"INSS"`) só quando o próprio valor é o assunto, como num teste de soma com o resultado calculado à mão.

## O que cobrir

Regra nova tem teste no mesmo commit (ou no seguinte, quando o plano separa): o caminho válido, cada invariante rejeitando a entrada inválida e as bordas (zero, negativo, vazio, limite de dia ou mês, virada de ano). Regra sem esses testes não está pronta. O que vai para a integração está [mais abaixo](#o-que-vai-para-a-integração).

Registro no container (DI, fonte do OpenTelemetry) não ganha teste próprio: é meio para outra coisa funcionar. O teste fica nessa outra coisa e falha sem o registro. O registro da fonte do outbox no `AddWorker` é coberto pelo span do Worker chegando ao Seq falso, e não por um teste que confere se a fonte tem ouvinte.

## Orquestração e chamada externa

**Código que orquestra ou fala com o mundo externo nunca recebe teste de unidade, só de integração.**

- **Unidade.** Fica com a regra de domínio e a tradução pura: o tipo que recebe valores e devolve valores ou `Result`, sem chamar nada fora do processo e sem encadear dependências. Exemplos: `ResultadoFerramentaServidor`, `GabaritoConciliacao`, `ConferenciaSugestao`, os validators e o `EstadoConciliacao`.
- **Integração.** Vai para lá o que orquestra (AppService, o laço do worker ou da conversa, o handler de ferramenta, o serviço que só encadeia chamadas) e o que fala com o mundo externo (API HTTP, SDK, servidor MCP, banco). Com dublê, o teste de unidade só confirma o roteiro que o próprio dublê escreveu. Os testes do adaptador da Pluggy com um `HttpMessageHandler` dublê (#255) não pegavam erro nenhum, e a cobertura foi para a integração da sincronização (#256).
- **Classe mista.** A parte pura sai para um tipo próprio, testado na unidade, e o encadeamento fica na integração, como a conferência dos argumentos da `registrar_sugestao`, que saiu para o `ConferenciaSugestao`.
- **Dublê inerte.** Um dublê que só preenche o construtor de um tipo puro e nunca é chamado não faz do teste um teste de orquestração, como o `McpClient` no `FerramentasPermitidasTests`.
- **Dublê na integração.** O banco e a API externa entram de verdade, num container do Testcontainers: o banco é o Postgres, e a API externa, um servidor que a simula (WireMock), chamado pelo adaptador, pelo `HttpClient` e pela configuração de produção, só com o endereço trocado pela configuração do teste (a regra está em "Integração sem dublê", abaixo), como é feito para a Pluggy. Dublê na porta só onde até o simulado não serve: a Claude API, cuja chamada real custaria dinheiro e cujas respostas o teste roteiriza a cada passo, pelo `IChatClient` roteirizado, a porta que não sai do processo, como o destino das sugestões do host (`IDestinoSugestoes`), e o relógio da API, trocado pelo `FakeTimeProvider` da fixture no mesmo instante do AutoFixture, para as janelas que dependem de hoje cobrirem as datas dos dados de teste.

**Cada teste de integração se pondera pelo custo-benefício.**

- O custo é o tempo de execução: processo filho, host novo, espera com prazo.
- O benefício é a chance de acontecer o erro que o teste protege, pesada pelo estrago: dado que sai da máquina, ferramenta que grava, custo de API.
- Sai o teste caro que protege um erro improvável e barato, e também o que outro teste de integração já cobre.
- O teste que não grava nada, ou só grava o arranjo, custa pouco (de meio a um segundo no `AgenteConciliacaoTests`): nele, até um estrago pequeno e visível, como um número errado no relato, justifica o teste.
- Antes de criar um teste, veja se o cenário cabe no arranjo de um teste existente sem que ele passe a conferir dois comportamentos.

## Exceção esperada

Use `ThrowExactly<T>()`, e não `Throw<T>()`, que também passa com uma exceção derivada de `T`: `registrar.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("lidas")`.

## Contagem

Contagem que acompanha uma coleção do cenário se confere com `HaveSameCount(colecao)`, e não com `HaveCount(colecao.Count)`: `transacoes.Should().HaveSameCount(fatura.Completa().Lancamentos)`. Vale também para a parte filtrada (`HaveSameCount(completo.Lancamentos.Where(l => l == extrato.TarifaRepetida))`). O `HaveCount` fica para o número que a estrutura do cenário fixa (`FaturaDeTeste.QuantidadeCartoes`) e para a conta sobre a coleção (`Lancamentos.Count + 1`).

## Nome do teste

`Metodo_Quando_Cenario_Deve_Resultado`, com `[Theory, DomainAutoData]` para gerar as entradas; o formato o build confere ([CF0009](../src/ControleFinanceiro.Analyzers/README.md#cf0009)). Um comportamento por teste, e sem relógio real: a data vem do `TimeProvider` fake ou do AutoFixture, nunca de `DateTime.Now`. A exceção é o servidor MCP: ele roda em outro processo, com o relógio da máquina, e o `FakeTimeProvider` do teste não chega lá. O teste de ferramenta cujo resultado depende de hoje lê o `TimeProvider.System`, o mesmo relógio do servidor, e escolhe dados que dão o mesmo resultado se o dia ou o mês virar no meio dele, como o do mês futuro no `BalancoMensalToolTests`. Quando não há cenário, porque o comportamento vale sempre, o `Quando` sai em vez de ganhar um cenário vazio: `Criar_Deve_GerarIdVersao7ParaCadaTransacao`, e não `Criar_Quando_Chamado_Deve_GerarIdVersao7ParaCadaTransacao`.

## Customizações realistas (só na integração)

`tests/ControleFinanceiro.Tests.Shared/AutoFixture/Customizations/Realistas/` troca os valores do AutoFixture por valores com cara de dado real: nome completo em pt-BR (com acento) do usuário e do beneficiário, com o alias do beneficiário em maiúsculas, renda entre R$ 1.500 e R$ 30.000 com centavos, descrição de desconto de contracheque. Elas:

- são **opt-in**: o `DomainFixture` não as aplica, porque os testes de domínio testam melhor as bordas com os decimais do `StrictDecimalCustomization`;
- servem aos testes de integração, em que o valor atravessa JSON e Postgres (acento no caminho UTF-8, centavos no `numeric`) e a falha precisa ser legível;
- usam o Bogus só onde o AutoFixture e o `Random` não dão conta: o nome de pessoa;
- têm seed fixa, para um teste que falhou gerar os mesmos dados de novo;
- geram só nomes, valores e descrições, nunca CPF, conta ou número de cartão completo.

## Testes de integração da API

`tests/ControleFinanceiro.WebApi.Tests` sobe a API em memória (`WebApplicationFactory`) contra um Postgres do Testcontainers. **Precisa do Docker rodando**: sem ele, os testes falham, não são pulados.

- **Pastas espelhadas.** O teste de `src/ControleFinanceiro.WebApi/Endpoints/<Area>/<Acao>/` mora em `tests/ControleFinanceiro.WebApi.Tests/<Area>/<Acao>/`. Na `WebApi.Tests` ficam só os testes, a `ApiCollection` (o xUnit exige a collection no assembly dos testes) e os arquivos que os testes de coerência das imagens leem. O `pre-push` usa esse espelho para rodar só os testes afetados (ver [harness.md](harness.md#testes-de-integração-afetados)), e o `scripts/harness/espelho-endpoints.test.mjs` confere, no CI e no `pre-push`, que toda pasta com um `*Endpoint.cs` tem o seu `*Tests.cs`.
- **O que os testes usam fica no `tests/ControleFinanceiro.Tests.Shared.Api`**, um projeto à parte para que mais de uma suíte de integração o use: a fixture em `Infraestrutura/`, o `ApiFixture` e os atributos em `AutoFixture/`, e as customizações de request e os helpers nas mesmas pastas `<Area>/` e `<Area>/<Acao>/` dos testes. Tudo nele é `public`, e nada depende de uma classe de teste. O que não precisa da API fica no `Tests.Shared`, que só depende do Domain.
- **`[ApiAutoData]`**, ou `[InlineApiAutoData(...)]`, é o `DomainFixture` com as customizações realistas, a do `ExtratoDeTeste` e as de request.
- **Customização de request.** A de cada endpoint mora na pasta `<Area>/<Acao>/` do `Tests.Shared.Api`, registrada no `ApiFixture`, como `CadastrarUsuarioRequestCustomization`, que monta o DTO a partir da entidade do fixture: `fixture.Register((Usuario u) => new CadastrarUsuarioRequest { ... })`. Todo teste que pede o request recebe um válido, e nenhum teste repete o mapeamento.
- **A fixture guarda o que vale para a suíte**; o que só uma classe de teste usa é montado nela.
- **Um container para a suíte.** A `ApiComPostgresFixture` fica na collection `ApiCollection`. Cada classe chama `ResetarBancoAsync()` no `InitializeAsync`, antes de cada teste, para o que um teste que falhou gravou ficar no banco para depuração.
- **Leitura de volta pelo banco**, com `ObterTodosAsync(db => db.Contas)` ou `ConsultarAsync`, num escopo novo e com `AsNoTracking`. O teste confere o que foi gravado, não o que a requisição tinha em memória.
- **Antes de escrever um helper, veja o que a `Infraestrutura/` do `Tests.Shared.Api` já oferece:**
  - `ApiComPostgresFixture` cadastra o usuário (`CadastrarUsuarioAsync`), dá o cliente que chama a API como ele (`CriarCliente(idUsuario)`) e lê as tabelas de volta. O `Client`, sem usuário, fica para o cadastro e para os testes do 401;
  - `CamposComErroAsync` lê os campos com erro do `ProblemDetails` da resposta.

### O que vai para a integração

Cada teste de integração sobe uma requisição HTTP e vai ao Postgres. Se cada borda de regra virar um teste de endpoint, a suíte fica lenta à medida que os endpoints chegam. Por isso a integração cobre **só o que depende da API e do banco juntos**:

- a requisição válida gravada e lida de volta;
- cada status que o endpoint decide (404, 409...), com o campo do erro. O 401 da requisição sem usuário válido vem da autenticação, e não do endpoint: o `AutenticacaoCabecalhoTests` confere o status, e o `AutenticacaoEndpointsTests`, que todo endpoint a exige, menos o cadastro do usuário. Endpoint novo não precisa de um teste desses;
- **um** 400 com todos os campos inválidos, que prova que o validator está ligado e que cada erro sai no campo certo;
- o que é risco do mapeamento do EF, visto pela API: entidade nova num agregado carregado, conversão de tipo.

Nada de teste que grava direto no banco, com SQL ou fora da API: a API é a única porta de entrada dos dados, então índice, `CHECK` e cascade não ganham teste próprio. A exceção é o cenário que nenhuma rota cria: ele é montado pelo serviço de domínio que o criaria e gravado pelo `DbContext`, como o `VincularAutomaticamenteAsync` da `VinculoExtensions`. Migration também não ganha teste, nem o dado que ela grava nas linhas existentes: o efeito se confere uma vez, à mão.

**O extrato e a fatura entram pela API.** O teste que parte de transações sincroniza pelo `POST sincronizacoes`, com a Pluggy simulada no container trazendo o `ExtratoDeTeste` ou a `FaturaDeTeste` que o AutoFixture monta e o relógio da API trocado, para a janela da sincronização cair nas datas do AutoFixture. No extrato, os beneficiários entram depois, pela fila de pendências e pelo cadastro em lote; na fatura, os cartões e os beneficiários entram antes de sincronizar, para as despesas nascerem na importação. O `ResolverEImportarExtratoAsync` e o `ResolverEImportarFaturaAsync` da `ImportacaoExtensions` fazem isso.

**Integração sem dublê.** O teste de integração exercita o código real, e a falha vem de uma situação que aconteceria em produção, como a transação concorrente que bloqueia a parcela enquanto o worker grava, com o timeout de comando curto no escopo. O que só um dublê provoca fica sem teste, a não ser que a parte que decide seja pura e possa ir para um tipo testado na unidade. Antes de concluir que só um dublê provoca uma falha, procure a entrada real que a provoca: na #290, um argumento que não converte, mandado pelo modelo, faz a ferramenta local do agente lançar. O `src` não ganha interface, opção nem parâmetro que só o teste usa: o teste troca o que a aplicação leria pela configuração dele, como um `appsettings` próprio, valores acrescentados ao `IConfiguration` ou variáveis de ambiente que um processo filho herda.

**Dublê, só se for necessário.** Antes de usar um, confira se o teste não passa pelo código real: cada dublê troca comportamento por suposição e enfraquece o teste. Quando é necessário, o de interface é NSubstitute, montado no teste; classe de dublê só quando o NSubstitute não alcança (`AggregateRootStub`).

O resto vai para a unidade:

| Regra | Onde |
|---|---|
| Borda de value object (limite do dia, trim, sufixo malformado) | `ControleFinanceiro.Domain.Tests`, no teste do value object |
| Invariante do agregado, ou regra de uma factory ou coleção de domínio (sufixo repetido no mesmo banco) | `ControleFinanceiro.Domain.Tests`, no teste do agregado, da factory ou da coleção |
| Regra que o validator acrescenta (código de SmartEnum, id vazio) | `<Acao>ValidatorTests`, na pasta do teste do endpoint, sem `ApiCollection`, com `TestValidate` |

O `AdicionarCartao` é o modelo: o que depende da API e do banco no `AdicionarCartaoEndpointTests` e a regra do código do banco no `AdicionarCartaoValidatorTests`.

```powershell
dotnet test tests/ControleFinanceiro.WebApi.Tests
dotnet test tests/ControleFinanceiro.WebApi.Tests --filter "FullyQualifiedName~ControleFinanceiro.WebApi.Tests.Usuarios.Cadastrar."
```
