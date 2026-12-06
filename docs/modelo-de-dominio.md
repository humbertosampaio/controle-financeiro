# Modelo de domínio

Retrato do `src/ControleFinanceiro.Domain`: agregados, entidades, value objects e como se referenciam. Mostra o que é estável (estrutura, relações, invariantes principais): as classes não listam propriedades, só os métodos que carregam regra de negócio. **Quem muda agregado, entidade, value object ou relação no Domain atualiza este arquivo no mesmo PR**; o `revisor-dominio` cobra.

Legenda:

- `<<AggregateRoot>>`: raiz de agregado, carregada e gravada inteira pelo seu repositório.
- `<<Entity>>`: entidade interna de um agregado, só alcançada pela raiz.
- `<<ValueObject>>` e `<<SmartEnum>>`: sem identidade, comparados pelo valor.
- `*--` composição (faz parte do agregado); `..>` referência por id a outro agregado; `--|>` herança.
- Ids são structs Vogen sobre `Guid` (`IdUsuario`, `IdDespesa`…), gerados com `FromNewVersion7Guid`.
- Todo agregado com `..> Usuario : IdUsuario` implementa `IPertenceAoUsuario` e é filtrado pelo usuário atual.

Entre agregados, a referência é sempre pelo id da raiz: nenhum agregado guarda outro nem entidade de outro.

## Agregados

```mermaid
classDiagram
    direction LR

    namespace Usuarios {
        class Usuario {
            <<AggregateRoot>>
        }
        class DescontoSalarial {
            <<Entity>>
        }
    }

    namespace Cartoes {
        class Cartao {
            <<AggregateRoot>>
            AlterarCicloFatura(DiaVencimentoCartao, DiaFechamentoCartao)
            PossuiBancoESufixo(Banco, SufixoCartao)
            EhDaMesmaFaturaQue(Cartao)
            ConferirVencimento(VencimentoFatura)
            VencimentoNoMes(MesReferencia)
            DataOcorrenciaQueVenceEm(MesReferencia, DiaValidoEmTodoMes)
        }
        class VencimentoFatura {
            <<ValueObject>>
            Criar(DateOnly)
            Projetado(MesReferencia, DiaVencimentoCartao)
            Mes
            EhOutraDataNoMesmoMes(VencimentoFatura)
            DiasAntesVencimento
            DiasDepoisVencimento
            AceitaPagamentoEm(DateOnly)
            MesesVencimentoFaturasPagaveisEm(Periodo)
            MesesPagamentoFaturasVencendoEm(MesReferencia)
            MesesVencimentoFaturasConcorrentes(MesReferencia)
            DateOnly (implícito)
        }
        class FaturaCartao {
            <<ValueObject>>
            Cartoes
            Banco
            Vencimento
            DoCartao(IdCartao, cartoesUsuario, MesReferencia)
            Importada(Banco, cartoesArquivo, cartoesUsuario, VencimentoFatura)
            TodasVencendoEm(cartoesUsuario, MesReferencia)
            Contem(IdCartao)
        }
        class FaturaCartaoAberta {
            <<ValueObject>>
            Fatura
            Vencimento
            Total
            Abrir(FaturaCartao, VencimentoFatura, transacoes)
            AceitaPagamento(ReaisPositivo, DateOnly)
        }
    }

    namespace Contas {
        class ContaBancaria {
            <<AggregateRoot>>
            PossuiBancoESufixo(Banco, SufixoConta)
        }
    }

    namespace Despesas {
        class DespesaRecorrente {
            <<AggregateRoot>>
            PossuiBeneficiarioEDescricao(IdBeneficiario, TextoObrigatorio)
        }
        class Despesa {
            <<AggregateRoot, abstract>>
            AlterarCategoria(IdCategoriaDespesa)
            PagamentoDoMes(MesReferencia)
            ValorVigenteDoMes(MesReferencia)
            PagamentoCobradoPor(IdTransacao)
            PagamentosRealizadosPor(IdTransacao)
            UsaTransacao(IdTransacao)
            AguardaVinculo(MesReferencia)
            PassaPelaConciliacao
            TransacaoConciliada
            FoiConciliada
            UsaTransacaoPelaConciliacao(IdTransacao)
            UsaTransacaoForaConciliacao(IdTransacao)
            TemPagamentoNoMes(MesReferencia)
            AguardaVinculoReaberto(MesReferencia)
        }
        class DespesaInteira {
            <<abstract>>
            MesReferencia
            ValorVigente
        }
        class DespesaSimples {
            PagarCom(IdTransacao, dataEfetiva, valorEfetivo)
            DesfazerPagamento(IdTransacao)
        }
        class IDespesaDoCartao {
            <<interface>>
            IdCartao
            FoiPagaApenasPelaFatura(FaturaCartao, IdTransacao)
            EstaPagaPelaFatura(FaturaCartao)
            PagarFatura(FaturaCartao, IdTransacao, dataPagamento)
            DesfazerPagamento(IdTransacao)
        }
        class DespesaAdiada {
            CriarCobrada(IdUsuario, IdBeneficiario, descricao, IdCategoria, dataOcorrencia, IdCartao, VencimentoFatura, Cobranca)
            EhPrevisaoDe(FaturaCartao, IdBeneficiario)
            CobrarCom(Cobranca)
            DesfazerCobranca(IdTransacao)
        }
        class DespesaParcelada {
            Criar(IdUsuario, IdBeneficiario, descricao, IdCategoria, dataOcorrencia, valor, IdCartao, vencimentoPrimeiraParcela, Parcela)
            ParcelaDoMes(MesReferencia)
            ParcelaCobradaPor(IdTransacao)
            ParcelasPagasPor(IdTransacao)
            EhDaCompra(ChaveCompraParcelada)
            ParcelaNumero(numero)
            CobrarParcela(Parcela, Cobranca)
            DesfazerCobranca(IdTransacao)
        }
        class ParcelaDespesa {
            <<Entity>>
            ValorProjetado
            ValorVigente
            MesReferencia
            TemCobranca
            CobrarCom(Cobranca)
            PagarFatura(IdTransacao, dataPagamento)
            DesfazerPagamento()
            DesfazerCobranca()
        }
        class Pagamento {
            <<ValueObject>>
            Pendente(valorProjetado, dataProjetada)
            Pago(valorProjetado, dataProjetada, dataEfetiva)
            PagarCom(IdTransacao, dataEfetiva, valorEfetivo)
            PagarPelaFatura(Cobranca, IdTransacao, dataPagamento)
            Reabrir()
            Reabrir(IdTransacao)
            ValorVigenteCom(Cobranca)
            FoiPagoPorTransacao
        }
        class Cobranca {
            <<ValueObject>>
        }
        class ChaveCompraParcelada {
            <<ValueObject>>
            DaTransacao(TransacaoCartao)
            DoLancamento(IdCartao, LancamentoCartao)
        }
        class ParcelaDaCompra {
            <<ValueObject>>
            DaTransacao(TransacaoCartao)
        }
        class CandidatoPagamentoFatura {
            <<ValueObject>>
            IdSaida
            FaturaCartaoAberta
            IdCartao
        }
    }

    namespace Sugestoes {
        class SugestaoVinculo {
            <<ValueObject>>
            IdTransacao
            IdDespesa
            NivelConfianca Confianca
            CriterioSugestao[] Criterios
            TextoObrigatorio Motivo
        }
    }

    namespace Beneficiarios {
        class Beneficiario {
            <<AggregateRoot>>
            RemoverAlias(Alias)
            Renomear(TextoObrigatorio)
            PossuiAlias(Alias)
            NomesSemDocumentos()
        }
        class AliasBeneficiario {
            <<ValueObject>>
        }
    }

    namespace Shared {
        class Alias {
            <<ValueObject>>
        }
    }

    namespace Categorias {
        class CategoriaDespesa {
            <<AggregateRoot>>
            RemoverAlias(Alias)
            PossuiAlias(Alias)
            PossuiNome(TextoObrigatorio)
            EhOutros
        }
        class AliasCategoria {
            <<ValueObject>>
        }
    }

    namespace Transacoes {
        class LancamentoCartao {
            <<ValueObject>>
        }
        class Transacao {
            <<AggregateRoot, abstract>>
            TextoBeneficiario
            AliasTextoBeneficiario
            AliasCategoriaBanco
            TemDocumento
            DescricaoEContraparteSemDocumentos
        }
        class TransacaoConta
        class TransacaoCartao {
            MesVencimentoFatura
            EhParcelada
            EhParcelaPaga
            EhCompraAVista
            EhPagamentoFaturaAnterior
            CompoeTotalFatura(FaturaCartao)
        }
        class Parcela {
            <<ValueObject>>
        }
    }

    namespace Importacoes {
        class ImportacaoArquivo {
            <<AggregateRoot, abstract>>
        }
        class ImportacaoExtrato {
            PeriodoNaoImportado(ultima)
        }
        class ImportacaoFatura {
            Vencimento
            MesVencimento
            TemOutroVencimentoNoMesmoMes(FaturaCartao)
            VencimentoImportado(FaturaCartao)
        }
        class FaturaCartaoImportadaEvent {
            <<DomainEvent>>
            IdUsuario
            IdImportacao
            IdCartao
        }
    }

    Usuario "1" *-- "*" DescontoSalarial
    Cartao ..> Usuario : IdUsuario
    ContaBancaria ..> Usuario : IdUsuario

    DespesaRecorrente ..> Usuario : IdUsuario
    DespesaRecorrente ..> Cartao : IdCartao (só no crédito)
    DespesaRecorrente ..> Beneficiario : IdBeneficiario
    DespesaRecorrente ..> CategoriaDespesa : IdCategoria

    Despesa <|-- DespesaInteira
    Despesa <|-- DespesaParcelada
    DespesaInteira <|-- DespesaSimples
    DespesaInteira <|-- DespesaAdiada
    IDespesaDoCartao <|.. DespesaAdiada
    IDespesaDoCartao <|.. DespesaParcelada
    IDespesaDoCartao ..> FaturaCartao : PagarFatura
    FaturaCartao ..> Cartao : IdCartao (os da mesma fatura)
    FaturaCartao *-- VencimentoFatura
    CandidatoPagamentoFatura *-- FaturaCartaoAberta
    FaturaCartaoAberta *-- FaturaCartao
    FaturaCartaoAberta *-- VencimentoFatura : o vencimento real
    FaturaCartaoAberta ..> TransacaoCartao : CompoeTotalFatura
    CandidatoPagamentoFatura ..> TransacaoConta : IdSaida
    DespesaParcelada "1" *-- "*" ParcelaDespesa
    DespesaInteira *-- Pagamento
    ParcelaDespesa *-- Pagamento
    DespesaAdiada *-- "0..1" Cobranca
    ParcelaDespesa *-- "0..1" Cobranca
    Despesa ..> Usuario : IdUsuario
    Despesa ..> Beneficiario : IdBeneficiario
    Despesa ..> CategoriaDespesa : IdCategoria (opcional)
    Despesa ..> DespesaRecorrente : IdDespesaRecorrente (quando gerada por uma)
    DespesaAdiada ..> Cartao : IdCartao
    DespesaParcelada ..> Cartao : IdCartao
    DespesaParcelada ..> ChaveCompraParcelada : EhDaCompra
    ChaveCompraParcelada ..> Cartao : IdCartao
    ParcelaDaCompra *-- ChaveCompraParcelada
    ParcelaDaCompra ..> TransacaoCartao : DaTransacao
    ChaveCompraParcelada ..> TransacaoCartao : DaTransacao
    ChaveCompraParcelada ..> LancamentoCartao : DoLancamento
    Despesa ..> TransacaoConta : IdTransacao (no Pagamento, a saída que pagou: o débito na simples, o pagamento da fatura na do cartão)
    Cobranca ..> TransacaoCartao : IdTransacao (a compra do cartão)
    SugestaoVinculo ..> Transacao : IdTransacao (a saída sem vínculo)
    SugestaoVinculo ..> Despesa : IdDespesa (a pendente sugerida)

    Beneficiario "1" *-- "*" AliasBeneficiario
    AliasBeneficiario *-- Alias
    AliasBeneficiario ..> Usuario : IdUsuario
    Beneficiario ..> Usuario : IdUsuario
    CategoriaDespesa "1" *-- "*" AliasCategoria
    AliasCategoria *-- Alias
    AliasCategoria ..> Usuario : IdUsuario
    CategoriaDespesa ..> Usuario : IdUsuario

    Transacao <|-- TransacaoConta
    Transacao <|-- TransacaoCartao
    TransacaoCartao *-- "0..1" Parcela
    Transacao ..> Usuario : IdUsuario
    Transacao ..> ImportacaoArquivo : IdImportacao
    TransacaoConta ..> ContaBancaria : IdConta
    TransacaoCartao ..> Cartao : IdCartao
    TransacaoCartao ..> FaturaCartao : CompoeTotalFatura
    ImportacaoArquivo <|-- ImportacaoExtrato
    ImportacaoArquivo <|-- ImportacaoFatura
    ImportacaoExtrato ..> ContaBancaria : IdConta
    ImportacaoFatura ..> Cartao : IdCartao
    ImportacaoFatura *-- VencimentoFatura
    ImportacaoFatura ..> FaturaCartao : TemOutroVencimentoNoMesmoMes, VencimentoImportado
    ImportacaoFatura ..> FaturaCartaoImportadaEvent : registra
    ImportacaoArquivo ..> Usuario : IdUsuario
```

### Invariantes que valem saber

- **Usuario**: `RendaLiquida` = renda bruta − descontos.
- **Cartao**: um por banco + sufixo em cada usuário. Só nasce pela `CartaoFactory`, que recebe os cartões do usuário: o `Criar` falha com `ErroCartaoJaCadastrado`, e o `ObterDosFinais` devolve o cartão de cada final de uma fatura, ou falha com `ErroCartoesNaoResolvidos`: a importação nunca cria cartão. O índice único da tabela é a rede para duas requisições ao mesmo tempo. O dia de vencimento e o de fechamento são obrigatórios, sem regra entre eles. Os dois podem ser alterados depois, e os dias novos valem só para as despesas geradas a partir daí: as já geradas e as parcelas já criadas guardam a data projetada do pagamento. O dia de vencimento vai de 1 a 24: o banco empurra o vencimento que cai em fim de semana ou feriado por até 4 dias, e com esse máximo o vencimento empurrado nunca muda de mês, nem em fevereiro. A compra importada é da fatura do arquivo que a trouxe (`TransacaoCartao.MesVencimentoFatura`), e não de um cálculo pela data dela. Os dias do cartão servem ao que ainda não veio em arquivo: o `DataOcorrenciaQueVenceEm` dá a data da compra que vence num mês pedido, para a previsão das recorrentes, e o `VencimentoNoMes`, o vencimento projetado da fatura do mês. O `ConferirVencimento` confere o vencimento de uma fatura importada com o ciclo cadastrado: ele cai do dia de vencimento até 4 dias corridos depois (`ToleranciaDiasVencimento`), e, fora disso, falha com um aviso que não impede a importação. Limitação aceita: a previsão das recorrentes não sabe do fechamento que o banco empurra, e a compra prevista para esses dias pode sair na fatura vizinha, até a compra real ser ligada a ela.
- **ContaBancaria**: uma por banco + sufixo em cada usuário, com o apelido padrão "&lt;tipo&gt; &lt;banco&gt; final &lt;sufixo&gt;". Só nasce pela `ContaBancariaFactory.ObterOuCriar`, que devolve a conta existente ou uma nova, e falha com `ErroContaDeOutroTipo` se a conta existe com outro tipo.
- **Beneficiario**: quem recebeu o dinheiro de uma saída, reconhecido no arquivo só pelos aliases, nunca pelo nome. Pode nascer sem alias (cadastro manual, sem arquivo). Cada alias aponta para um beneficiário só em cada usuário: o beneficiário só nasce e só ganha alias pela `BeneficiarioFactory`, que recebe os beneficiários do usuário: o `Resolver` aplica um lote inteiro ou nada (`BeneficiarioNovo`, com ou sem alias, e `AliasBeneficiarioExistente`) e falha com `ErroAliasBeneficiarioJaAtribuido`. O nome não é único: o usuário o escolhe livremente. O índice único `(id_usuario, texto_normalizado)` é a rede, e por isso o `AliasBeneficiario` guarda o `IdUsuario`. Renomear e remover alias não passam pela factory.
- **CategoriaDespesa**: categoria de despesa do usuário. Os aliases são as categorias do banco que ele associou a ela; a busca casa só com eles, nunca com o nome. O nome é único em cada usuário, comparado sem caixa, acentos e espaços repetidos, e cada alias aponta para uma categoria só. A categoria só nasce, só ganha alias e só é renomeada pela `CategoriaDespesaFactory`, que recebe as categorias do usuário: o `Resolver` aplica um lote inteiro ou nada (categorias novas, com ou sem alias, e aliases para as existentes) e falha com `ErroCategoriaJaCadastrada` ou `ErroAliasCategoriaJaAtribuido`. O índice único `(id_usuario, texto_normalizado)` dos aliases é a rede. Todo usuário tem a categoria `Outros` (`CategoriaDespesa.NomeOutros`), criada junto com ele pela `CriarOutros`: é achada pelo nome, então não pode ser renomeada (`ErroCategoriaOutrosNaoRenomeavel`). Remover alias não passa pela factory.
- **DespesaRecorrente**: beneficiário e categoria obrigatórios; cartão obrigatório no crédito e proibido nas outras formas. Só nasce pela `DespesaRecorrenteFactory`, com uma entrada por forma de pagamento (`CriarNoCredito`, com o `Cartao`, e `CriarSemCartao`), que recebe o beneficiário, a categoria e o cartão do usuário e as recorrentes dele: falha com `ErroDespesaRecorrenteJaCadastrada` quando ele já tem uma do mesmo beneficiário com a mesma descrição, sem contar caixa, acentos e espaços repetidos.
- **Conciliação e vínculo**: conciliação é o processo de casar o extrato com as despesas; vínculo é a ligação entre uma transação e uma despesa que esse processo cria. A conciliação automática vincula as parcelas pelo outbox, e a da despesa prevista pela recorrente espera o vínculo que o agente sugere e o usuário confirma.
- **Despesas**: datas sem hora nem fuso (`DateOnly`). Beneficiário obrigatório e categoria opcional (a fatura do Mercado Pago não traz categoria). A gerada por uma recorrente guarda o `IdDespesaRecorrente`. `DespesaSimples` não aceita crédito: o `Criar` a registra paga no dia em que ocorre, e o `Prever` a gera pendente, com o pagamento projetado para esse dia; `DespesaAdiada` é sempre crédito, guarda o `IdCartao` e tem o pagamento pendente no mês de vencimento da fatura em que a ocorrência cai, no dia de vencimento do cartão; `DespesaParcelada` é sempre crédito, só nasce pela `DespesaParceladaFactory`, guarda o `IdCartao` e tem uma `ParcelaDespesa` por mês consecutivo, de 1 ao total, todas com o mesmo valor: as anteriores à parcela informada nascem pagas, com o vencimento projetado como data efetiva, e as demais, pendentes. A `ParcelaDespesa` só é criada pela raiz. A categoria de qualquer despesa pode ser trocada depois, mas não removida. O mês de referência mora no `Pagamento`, e a `DespesaInteira` e a `ParcelaDespesa` o leem dele (`MesReferencia`). O `PagamentoDoMes` dá o pagamento que cai num mês: o da `DespesaInteira` quando o mês é o dela, o da parcela daquele mês na `DespesaParcelada`, ou nada. Duas buscas fazem o caminho inverso a partir da transação: o `PagamentoCobradoPor` dá o pagamento da despesa do cartão ou da parcela que a compra cobrou, ou nada (a simples não é cobrada), e o `PagamentosRealizadosPor`, os pagamentos que a transação pagou; na parcelada, o `ParcelaCobradaPor` e o `ParcelasPagasPor` dão as próprias parcelas. O `UsaTransacao` junta as duas: a transação pagou ou cobrou algum pagamento da despesa. O `AguardaVinculo` diz se a despesa espera uma transação no mês: o pagamento do mês está pendente e nenhuma compra do cartão o cobrou (a cobrada, pendente só da fatura, já tem a dela). O `PassaPelaConciliacao` diz se a despesa passa pela conciliação da despesa prevista: só a gerada pela recorrente nasce à espera do vínculo, que o agente sugere. A `TransacaoConciliada` é a transação desse vínculo: a saída que pagou a simples ou a compra que cobrou a adiada. A despesa lançada avulsa vinculada depois e as parcelas, que a conciliação automática vincula, ficam de fora. O `FoiConciliada` diz se o vínculo já existe. O `UsaTransacaoPelaConciliacao` diz se a transação é essa, o `TemPagamentoNoMes` diz se a despesa tem pagamento no mês, e o `UsaTransacaoForaConciliacao` e o `AguardaVinculoReaberto` leem o mês como se esse vínculo não existisse, para a avaliação do agente. O `ValorVigenteDoMes` dá o valor que vale para o pagamento do mês: o efetivo quando pago, o cobrado quando a fatura o cobrou, senão o projetado.
- **Cobrança e pagamento**: só a despesa muda, e a `Transacao` é apenas lida; a cobrança e o pagamento da simples só nascem e só se desfazem pelo `VinculoTransacaoService`, e o pagamento da despesa do cartão nasce pelo `PagamentoFaturaService`. A `DespesaSimples` é paga pela própria saída da conta: o `Pagamento` guarda a transação (`IdTransacao`), a data e o valor efetivos. Na despesa do cartão há dois fatos: a **cobrança**, a compra lançada na fatura, que liga a transação do cartão à `DespesaAdiada` ou à `ParcelaDespesa` e fixa o valor real (`Cobranca`), e o **pagamento**, a saída da conta que pagou a fatura. Cobrar não paga: o `Pagamento` continua como está, pendente, ou pago, na parcela que nasceu paga. Sem status novo: "cobrada e não paga" é derivado, e o valor vigente é o cobrado. Uma transação cobra no máximo uma despesa ou parcela, e cada uma é cobrada por uma compra só (`ErroDespesaJaCobrada`); uma saída paga no máximo uma simples, enquanto um pagamento de fatura paga várias despesas do cartão, e só elas: a saída que paga uma não paga a outra. Valor diferente do projetado é aceito, sem tolerância e sem mudar as parcelas seguintes. O `Pago` sem transação tem o efetivo igual ao projetado, e a simples que nasceu paga sem transação aceita a saída. Desfazer é pelo tipo da transação: o `DesfazerPagamento` volta a simples para pendente, com os efetivos nulos, e o `DesfazerCobranca` tira a cobrança; a despesa do cartão paga por transação falha com `ErroDespesaJaPaga`, e a parcela que nasceu paga perde a cobrança e continua paga. A transação ligada não pode ser apagada: as FKs impedem, conferidas só no commit para a cascata do usuário funcionar. O `ConciliacaoParcelasService` cobra as parcelas de uma vez, sempre pela regra da parcelada do `VinculoTransacaoService`, e a idempotência vem do estado: só entram transação livre e parcela sem cobrança. Limitação aceita: conciliar de novo refaz uma cobrança desfeita, porque a recusa não é registrada (#123). Quem desfaz para trocar gêmeas liga manualmente em seguida. O domínio fala em cobrança e pagamento; "vínculo" fica na fronteira (rotas, `prever_vinculo`, `confirmar_vinculo`, `ErroTransacaoJaVinculada`).
- **Pagamento da fatura**: o `PagamentoFaturaService` paga a fatura com uma saída da conta, de qualquer conta do usuário, informada com um cartão e o mês de vencimento; a entrada no cartão nunca paga. A fatura (`FaturaCartao`) junta os cartões que saem nela (`Cartao.EhDaMesmaFaturaQue`: mesmo banco, dia de vencimento e dia de fechamento), como os finais do C6, e o mês de vencimento. Só a despesa do cartão (`IDespesaDoCartao`: a adiada e a parcelada) é paga assim: o `PagarFatura`, que só o serviço alcança, paga o pagamento que vence no mês da fatura quando a despesa é de um cartão dela e o pagamento tem cobrança e está pendente (`Pagamento.PagarPelaFatura`), com a data da saída e o valor cobrado como efetivo, e deixa o resto como está, inclusive a parcela que nasceu paga. Cada despesa muda sozinha. Repetir com a mesma saída e a mesma fatura paga as cobranças que chegaram depois; a saída que já pagou outro mês ou outra fatura (`FoiPagaApenasPelaFatura` falso) falha com `ErroTransacaoPagaOutraFatura`, e, sem nada a pagar, com `ErroFaturaSemCobrancaPendente`, que costuma ser o mês ou o cartão errado. Limitações aceitas: pagamento parcial e rotativo ficam fora, e valor e data da saída não bloqueiam, porque o acerto da ligação é de quem liga. O `Desfazer` desfaz o pagamento pela saída: as despesas do cartão e as parcelas que ela pagou voltam a pendente pelo `DesfazerPagamento` (`Pagamento.Reabrir(IdTransacao)`), com a cobrança preservada, e cada uma muda sozinha. A despesa do cartão que a saída não pagou falha com `ErroTransacaoNaoPagouADespesa`, que vem da própria despesa; o serviço só cria esse erro quando a saída não pagou nenhuma despesa do cartão. A simples paga pela mesma saída fica como está, porque se desfaz pelo `VinculoTransacaoService`.
- **Candidatos a pagamento de fatura**: o `CandidatosPagamentoFaturaService` aponta, sem gravar nada, a saída da conta que provavelmente pagou uma fatura (`CandidatoPagamentoFatura`), e a ligação continua explícita, pelo `PagamentoFaturaService`. A fatura do mês `M` é cada grupo do `FaturaCartao.TodasVencendoEm`, e a `FaturaCartaoAberta.Abrir` dá o total dela, `−Σ Valor` das transações com `TransacaoCartao.CompoeTotalFatura`: de um cartão dela, trazidas pela fatura que vence em `M` (`MesVencimentoFatura`), sem o pagamento da anterior; entram as compras, as parcelas, os estornos e as tarifas, e só há candidato com total positivo. O vencimento é o real, o que a importação da fatura gravou (`ImportacaoFatura.VencimentoImportado`): a fatura sem importação no mês fica de fora, e a regra de um vencimento por fatura deixa usar o de qualquer importação dela. A fatura já paga por uma saída (`IDespesaDoCartao.EstaPagaPelaFatura`, pelo `Pagamento.FoiPagoPorTransacao`) fica de fora, assim como a saída que já pagou alguma despesa. A saída candidata é uma `TransacaoConta` com `EhSaida`, com o valor exatamente igual ao total e a data na janela do `VencimentoFatura.AceitaPagamentoEm` (`FaturaCartaoAberta.AceitaPagamento`): de 7 dias antes a 7 dias depois do vencimento, em dias corridos, com as pontas. Só vale o par único nos dois sentidos, uma saída só para a fatura e uma fatura só para a saída; o empate e a ausência ficam para a ligação manual. O empate conta também as faturas dos meses vizinhos, cujas janelas cruzam as dos meses pedidos (`MesesConferidos`), e por isso o candidato é o mesmo pela importação do extrato, pela da fatura e pela consulta do mês. O candidato guarda a saída pelo id (`IdSaida`), e o `IdCartao` é o menor id da fatura, para a escolha não depender da ordem. Limitações aceitas: o pagamento em mais de uma saída, o parcial e o com centavos de diferença (IOF, tarifa) não viram candidato.
- **ChaveCompraParcelada**: reconhece a mesma compra parcelada entre faturas, por cartão, data, descrição normalizada e total de parcelas. Recebe a descrição já como `TextoNormalizado`. A `DespesaParcelada` não a guarda: o `EhDaCompra` a monta para comparar.
- **Transacao**: base abstrata da `TransacaoConta`, que veio do extrato de uma conta e guarda o `IdConta`, e da `TransacaoCartao`, que veio da fatura de um cartão e guarda o `IdCartao`; o tipo é a origem, e não há campo que a diga. Valor com sinal do ponto de vista do usuário (negativo é saída). A da conta só nasce pela `LoteTransacoesContaFactory`, e a do cartão, pela `LoteTransacoesCartaoFactory`: cada uma confere que a importação é da mesma conta ou do mesmo cartão, aplica as conferências comuns do `LoteTransacoes` (a conta ou o cartão é do usuário, nenhum id do banco se repete no lote, todo texto de beneficiário já é alias de um beneficiário do usuário e toda categoria do banco já é alias de uma categoria dele) e garante a `ChaveDeduplicacao` do lote. A identidade é o `IdTransacao`; a chave só reconhece o lançamento numa reimportação. Guarda a importação que a criou: a reimportação não a recria, então ela fica ligada à primeira importação que a trouxe. O `TextoBeneficiario`, calculado e sem coluna, é o texto do arquivo que diz quem recebeu o dinheiro de uma saída; a base o declara, e cada filha aplica a regra do seu lançamento (`LancamentoConta` ou `LancamentoCartao`). O beneficiário é o que tem esse texto como alias, resolvido na leitura: a transação não guarda o id dele. Só a `TransacaoCartao` tem parcela (`EhParcelada`, e o `EhParcelaPaga` na saída parcelada), compra à vista (`EhCompraAVista`: saída sem parcela, com alias do beneficiário), a marca do pagamento da fatura anterior e o mês da fatura. O `EhPagamentoFaturaAnterior` é copiado do lançamento; a transação importada antes da marca fica falsa, e a reimportação não a atualiza. O `MesVencimentoFatura` é o mês da fatura que trouxe a transação, copiado da importação que a criou. A importação de uma fatura com vencimento em outro mês, que é outra fatura, não o muda: só as transações novas pegam o mês novo. Com outra data no mesmo mês, a importação é recusada (`ImportacaoFatura`). Quem recebe o id da transação de fora (o `VinculoTransacaoService`, o `PagamentoFaturaService` e o `ObterQueUsaAsync`) recebe a `Transacao` e decide pelo tipo; quem só trabalha com uma origem recebe a filha.
- **Parcela**: a parcela que o banco informou (`3/10`), com total a partir de 2 e número de 1 ao total. A compra à vista, e a `1/1`, não têm parcela. Só a fatura traz parcela, então só o `LancamentoCartao` e a `TransacaoCartao` a têm, e a `TransacaoCartao` diz se é parcelada pelo `EhParcelada`; o `CK_transacoes_parcela` repete no banco que só a linha do cartão tem parcela. Não é a `ParcelaDespesa`.
- **ImportacaoArquivo**: base abstrata da `ImportacaoExtrato`, de uma conta (`IdConta`), e da `ImportacaoFatura`, de um cartão (`IdCartao`). As duas só nascem pela `ImportacaoArquivoFactory`, que tira o usuário e o id da própria conta ou do próprio cartão, antes do lote de transações. Só a da fatura tem vencimento: o `Vencimento` (`VencimentoFatura`) é obrigatório nela, com o `MesVencimento` derivado. Uma fatura tem um vencimento só: o `Registrar` do cartão falha com `ErroFaturaJaImportadaComOutroVencimento`, sem registrar nada, quando um cartão da mesma fatura (`Cartao.EhDaMesmaFaturaQue`, pelo ciclo atual dos cartões) já tem uma importação com vencimento no mesmo mês e em outra data (`ImportacaoFatura.TemOutroVencimentoNoMesmoMes`, que recebe a `FaturaCartao.Importada` do arquivo). A conferência (`ConferirVencimentoFatura`) é pública, para a prévia da API, que não registra importação, e compara com qualquer importação desses cartões no mês, e não só com as das linhas repetidas: um arquivo parcial seguido de outro sem linha em comum também é recusado. Não há índice único, porque a regra depende do ciclo dos cartões, que não é coluna da importação. Corrigir um vencimento importado errado depende de desfazer a importação (#54). Quantas eram novas não fica nela: são as transações ligadas a ela. O `ImportacaoExtrato.PeriodoNaoImportado` aponta o buraco entre a importação anterior da mesma conta e esta, e recusa a importação de outra conta. A `ImportacaoFatura` registra, ao nascer, o `FaturaCartaoImportadaEvent` (em `Importacoes/Eventos/`, com o usuário, a importação e o cartão), que o commit grava no outbox: uma fatura com dois finais gera dois eventos. A `ImportacaoExtrato` não registra evento.

### Erros

Cada falha prevista que é uma situação de negócio com nome próprio é um tipo derivado do `Erro` abstrato, na pasta do seu agregado, com igualdade só pelo `Codigo`; quem chama decide pelo tipo, e o endpoint mapeia cada tipo para um status. Valor que não pertence ao conceito, como a validação de um value object, falha com mensagem em texto (`Result<T>`).

| Erro | Agregado | Quando |
|---|---|---|
| `ErroCartaoJaCadastrado` | `Cartoes` | O usuário já tem um cartão do banco com o mesmo final. |
| `ErroCartoesNaoResolvidos` | `Cartoes` | A fatura a importar tem um final sem cartão do usuário no banco dela. Não traz os finais: a tela refaz a prévia. |
| `ErroAliasBeneficiarioJaAtribuido` | `Beneficiarios` | O alias já é de outro beneficiário do usuário; traz o id desse beneficiário. |
| `ErroBeneficiariosNaoResolvidos` | `Beneficiarios` | O arquivo a importar tem uma saída cujo texto de beneficiário ainda não é alias de nenhum beneficiário do usuário. Não traz os textos: a tela refaz a prévia. |
| `ErroCategoriasBancoNaoResolvidas` | `Categorias` | O arquivo a importar tem um lançamento cuja categoria do banco ainda não é alias de nenhuma categoria do usuário. Não traz os textos: a tela refaz a prévia. |
| `ErroContaDeOutroTipo` | `Contas` | O usuário já tem a conta, mas de outro tipo. |
| `ErroFaturaJaImportadaComOutroVencimento` | `Importacoes` | Um cartão da mesma fatura já tem importação com vencimento no mesmo mês e em outra data, pela `ImportacaoArquivoFactory.ConferirVencimentoFatura`: cada fatura tem um vencimento só. |
| `ErroVencimentoIncompativelComFatura` | `Importacoes` | O vencimento da fatura não fecha com as datas das compras dela, pela regra do `Fatura.ConferirVencimento`: costuma ser a data digitada errada ou o arquivo de outra fatura. |
| `ErroOrigemNaoPertenceAoUsuario` | `Transacoes` | A conta ou o cartão do lote é de outro usuário. |
| `ErroIdentificadorRepetido` | `Transacoes` | Dois lançamentos do lote têm o mesmo id do banco. |
| `ErroTransacaoJaVinculada` | `Despesas` | A transação já paga ou cobra uma despesa, que pode ser a mesma do pedido; traz o id dela. |
| `ErroDespesaJaPaga` | `Despesas` | A simples já foi paga por outra saída, ou, ao desfazer a cobrança, a despesa do cartão já foi paga por transação. Desfaz-se o pagamento antes. |
| `ErroDespesaJaCobrada` | `Despesas` | A despesa do cartão ou a parcela já foi cobrada por outra compra. Para trocar, desfaz-se a cobrança antes. |
| `ErroTransacaoNaoEhSaida` | `Despesas` | A transação é uma entrada ou tem valor zero. |
| `ErroOrigemIncompativelComDespesa` | `Despesas` | Simples paga com cartão; adiada cobrada pela conta ou por outro cartão; parcelada cobrada por outro cartão. |
| `ErroTransacaoPagaOutraFatura` | `Despesas` | No pagamento da fatura: a saída já pagou despesas de um cartão de outra fatura ou de outro mês. Desfaz-se esse pagamento antes. |
| `ErroFaturaSemCobrancaPendente` | `Despesas` | No pagamento da fatura: nenhuma despesa dos cartões da fatura, no mês, tem cobrança e está pendente. |
| `ErroParcelaIncompativelComDespesa` | `Despesas` | Transação com parcela numa despesa inteira, sem parcela numa parcelada, ou parcela de outra compra. |
| `ErroTransacaoNaoCobrouADespesa` | `Despesas` | No desfazer: a compra do cartão não cobrou a despesa nem as parcelas dela. |
| `ErroTransacaoNaoPagouADespesa` | `Despesas` | No desfazer do vínculo ou do pagamento da fatura: a saída da conta não pagou a despesa. |

## Importação de um extrato ou de uma fatura

O extrato, a fatura e os seus lançamentos são value objects: não têm identidade nem são gravados, mas são linguagem do negócio.

- **Extrato:** o adaptador de cada layout produz o `Extrato`, a `ImportacaoArquivoFactory` registra a `ImportacaoExtrato`, a `LoteTransacoesContaFactory` transforma os `LancamentoConta` em `TransacaoConta` ligadas a ela e a `ConferenciaSomaPeriodo`, antes da gravação, compara a soma do período com o que já estava gravado mais as novas.
  - Quando o arquivo não traz a conta (`ExtratosContaInformada`, como o do Mercado Pago), o usuário informa o sufixo, e o adaptador o recebe.
  - Quando o arquivo traz o saldo inicial, ele vira o saldo da véspera do primeiro dia: o primeiro dia também é conferido, e o saldo final tem de ser o do último dia.
  - O período de um arquivo que não o declara vai da primeira à última data dos lançamentos.
- **Fatura:** o adaptador produz a `Fatura`, a `CartaoFactory.ObterDosFinais` devolve um cartão por final, e cada cartão ganha a sua `ImportacaoFatura` e o seu lote de `TransacaoCartao`, pela `LoteTransacoesCartaoFactory`, todos gravados juntos. A fatura não tem saldo, então não há conferência de soma nem aviso de período não importado.
  - Os layouts da lista `Faturas` entram pela mesma rota, escolhidos pelo campo `layout`.
  - A fatura do Mercado Pago identifica cada lançamento pelo número da transação, com a parcela e o valor (a identidade composta pelo identificador do banco), porque a parcela seguinte da mesma compra traz o mesmo número. O pagamento da fatura vem sem final e vai para o menor final do arquivo.
  - Limitação aceita no C6: duas compras à vista idênticas no dia do fechamento, uma em cada fatura, ganham a mesma chave, e a da segunda fatura é descartada.
  - Cada saída com parcela que ainda não tem despesa vira uma `DespesaParcelada` do cartão, pela `DespesaParceladaFactory`, gravada no mesmo commit das transações. O beneficiário e a categoria são os que têm os textos do lançamento como alias; sem categoria do banco, a despesa fica sem categoria. A parcela informada vence na data exata da fatura importada, e as outras, no mês delas, contado a partir do dela, no dia de vencimento do cartão.
  - A mesma compra é reconhecida pela `ChaveCompraParcelada`: cartão, data, descrição normalizada e total de parcelas. O valor fica de fora, e uma descrição alterada pelo banco entre faturas gera outra despesa. Compras gêmeas (mesma chave e mesmo número na mesma fatura) viram uma despesa cada; compras distintas com a mesma chave em faturas diferentes viram uma só. No empate entre números da mesma chave, vale o menor.
  - A importação só cria: reimportar ou importar a fatura seguinte não altera a despesa existente. A ligação das parcelas com as transações é posterior, numa operação à parte (`ConciliacaoParcelasService`), e cada `ImportacaoFatura` deixa no outbox o `FaturaCartaoImportadaEvent`, que o worker trata depois chamando a conciliação. Até a #123, a conciliação automática refaz o vínculo que foi desfeito e deixado livre, na próxima fatura importada. Não há índice único nessa chave, então duas importações ao mesmo tempo podem criar a mesma despesa duas vezes.
  - Cada compra à vista nova (`TransacaoCartao.EhCompraAVista`: saída sem parcela, com alias do beneficiário) sem despesa prevista vira uma `DespesaAdiada` já cobrada por ela (`CriarCobrada`) e pendente, pela `DespesaAdiadaFactory`, gravada no mesmo commit, com o beneficiário e a categoria pelos aliases, como na parcelada. O pagamento da fatura e o estorno chegam como entrada e ficam de fora. A adiada criada vence na data exata da fatura importada. A previsão (`EhPrevisaoDe`) é a adiada sem cobrança do mesmo beneficiário, no mês de vencimento da fatura importada e num cartão da mesma fatura, para a recorrente prevista num final e cobrada noutro; cada uma cobre uma compra só, e a factory recebe as novas de todos os cartões do arquivo de uma vez para isso valer entre os finais. A importação não cobra a prevista: quem a liga à compra é o vínculo. Só as transações novas entram, então reimportar não cria de novo, e as compras à vista importadas antes desta regra não ganham despesa. Limitações aceitas: a adiada criada por engano (alias diferente da previsão) não pode ser excluída, e uma previsão já usada por uma compra numa importação volta a valer na importação seguinte enquanto não for cobrada.
- **Vencimento:** a fatura só é importada quando o vencimento fecha com as compras dela (`Fatura.ConferirVencimento`), e esta conferência vem antes de todas as outras. A prévia da API também confere.
- **Cartões resolvidos:** a fatura só é importada quando todo final já tem cartão do usuário no banco dela: a `CartaoFactory.ObterDosFinais` falha com `ErroCartoesNaoResolvidos`, e nada é gravado. A prévia marca os finais sem cartão (`Cadastrado: false`), e o usuário os cadastra antes de importar. Esta conferência vem logo depois da do vencimento, porque sem os cartões não há lote.
- **Beneficiários resolvidos:** o extrato e a fatura só são importados quando todo texto de beneficiário das saídas já é alias de um beneficiário do usuário. As duas factories do lote recebem os beneficiários do usuário e, pelo `LoteTransacoes`, com o `AliasesBeneficiarioPendentes.Conferir`, aplica a mesma regra da prévia aos lançamentos do lote: falha com `ErroBeneficiariosNaoResolvidos`, e nada é gravado. Na fatura, cada cartão confere o seu lote, e o primeiro que falha interrompe a importação. A conferência vem depois da do id do banco repetido, para os problemas do próprio arquivo aparecerem primeiro.
- **Categorias do banco resolvidas:** pela mesma regra, o arquivo só é importado quando toda categoria do banco, de qualquer lançamento (inclusive a entrada e o estorno, que abate o gasto da categoria), já é alias de uma categoria do usuário. As duas factories do lote recebem as categorias do usuário e conferem, pelo `LoteTransacoes`, com o `AliasesCategoriaPendentes.Conferir`, que falha com `ErroCategoriasBancoNaoResolvidas`. As conferências do lote seguem a ordem: id do banco repetido, beneficiários, categorias; com beneficiário e categoria pendentes, sai o erro de beneficiário, e a prévia da fatura lista as duas pendências. Nenhum leitor de extrato preenche a categoria do banco hoje, então a prévia do extrato ainda não a lista; ela ganha a lista junto com o primeiro layout de extrato que a trouxer. Para deixar uma categoria do banco de lado, o usuário a associa à Outros. A transação não guarda o id da categoria: ela é resolvida na leitura.

- **Extrato**: só nasce com os saldos fechando. O `Criar` falha quando um dia contábil traz mais de um saldo, quando falta o saldo de um dia ou quando os lançamentos de um dia não levam o saldo do dia anterior ao saldo do dia. Agrupa pela data contábil; o primeiro dia só serve de base, e os dias contábeis depois do fim do período ficam de fora. As mensagens citam só as datas. O adaptador que conhece o saldo de abertura o passa como o saldo da véspera, e aí o primeiro dia com lançamento também é conferido.
- **IdentidadeLancamento**: única, pelo identificador do banco que basta sozinho (o `REFERENCE_ID` do extrato do Mercado Pago), ou composta, campo a campo. A composta começa pela data, quando o banco não dá identificador, ou por um identificador do banco que não basta sozinho, como o número que se repete nas parcelas da mesma compra. Só a única não pode se repetir no lote; as compostas iguais se distinguem pelo ordinal da `ChaveDeduplicacao`.
- **Lancamento**: base abstrata da linha do arquivo que vira transação: o `LancamentoConta`, do extrato, e o `LancamentoCartao`, da fatura, cada um com o seu `Criar`. Traz a categoria do banco quando o layout a traz, fora da identidade. O `TextoBeneficiario` diz quem recebeu o dinheiro de uma saída: a contraparte no `LancamentoConta` e a descrição no `LancamentoCartao`; a entrada (inclusive o estorno e o pagamento da fatura) não tem. A prévia da importação o lê antes de existir transação. O `AliasTextoBeneficiario` e o `AliasCategoriaBanco` são nulos quando o texto falta ou fica vazio depois de normalizado. Só o `LancamentoCartao` tem parcela (`Parcela`, `EhAVista` e `PrimeiroMesVencimentoPossivel`) e o `EhCompraParcelada`, a saída com parcela, com alias do beneficiário. O `EhPagamentoFaturaAnterior` marca a linha da fatura que é o pagamento da fatura anterior e só nasce pelo `LancamentoCartao.PagamentoFaturaAnterior`, sem parcela e com valor não negativo; continua sendo uma entrada no cartão e não paga despesa. A marca fica fora da identidade, então reimportar não muda a chave, e entra na igualdade, como a categoria. Duas linhas com os mesmos campos são iguais como valor, e uma linha da conta nunca é igual a uma do cartão: a base declara o `ComponentesIgualdadeOrigem`, que cada filha preenche, e o usa na própria igualdade. Quem distingue duas linhas iguais é a posição no lote, na `ChaveDeduplicacao`.
- **LancamentoContabilizado**: o lançamento com o dia contábil em que entrou no saldo. A data contábil só serve à conferência de saldo do `Extrato` e não é gravada.
- **Fatura**: o banco, o vencimento (`VencimentoFatura`) e os lançamentos na ordem do arquivo, com pelo menos um. O vencimento vem do arquivo no Mercado Pago, que o traz em toda linha, e do usuário no C6, cujo arquivo não traz vencimento nem fechamento (`LayoutArquivoImportacao.FaturasVencimentoInformado`). O `ConferirVencimento` olha só as compras, as saídas: falha com `ErroVencimentoIncompativelComFatura` quando uma compra à vista é do dia do vencimento ou depois, ou quando o mês do vencimento fica antes do primeiro mês em que a compra pode vencer (`LancamentoCartao.PrimeiroMesVencimentoPossivel`: o mês da data, avançado um mês por parcela anterior) ou mais de `MaximoMesesAteVencimento` (2) meses depois dele. Separa os lançamentos por final (`Sufixos`, `LancamentosCartao`) e dá o período de cada cartão, da menor à maior data de compra (`PeriodoCartao`), e o da fatura inteira, de todos os cartões (`Periodo`). Um final fora da fatura é bug de quem chama. A linha do pagamento da fatura anterior chega marcada (`EhPagamentoFaturaAnterior`): o Mercado Pago a marca pelo tipo do lançamento, e o C6, que não tem coluna de tipo, pela descrição igual ao rótulo fixo do banco. Um rótulo diferente deixa de marcar a linha. O `ConferirPagamentoAnterior` falha quando nenhum lançamento do arquivo é o pagamento, e a importação grava assim mesmo, com o texto da falha como aviso na resposta da API e na prévia e na confirmação do servidor MCP: na primeira fatura do cartão e depois de uma fatura zerada isso é esperado, e nas demais costuma ser o rótulo ou o tipo que mudou.
- **LancamentoFatura**: o lançamento com o final do cartão que fez a compra. O final só separa os cartões e não é gravado: a transação guarda o id do cartão.

```mermaid
classDiagram
    direction LR

    class Extrato {
        <<ValueObject>>
        Criar()
    }
    class Fatura {
        <<ValueObject>>
        Criar()
        Vencimento
        Periodo
        LancamentosCartao(sufixo)
        PeriodoCartao(sufixo)
        ConferirPagamentoAnterior()
        ConferirVencimento()
    }
    class LancamentoFatura {
        <<ValueObject>>
    }
    class VencimentoFatura {
        <<ValueObject>>
    }
    class Parcela {
        <<ValueObject>>
        QuantidadeParcelasAnteriores
    }
    class CartaoFactory {
        <<service>>
        ObterDosFinais(IdUsuario, cartoesDoUsuario, banco, sufixos)
    }
    class Cartao {
        <<AggregateRoot>>
    }
    class LancamentoContabilizado {
        <<ValueObject>>
    }
    class Lancamento {
        <<ValueObject, abstract>>
        ValorAbsoluto
        TextoBeneficiario
        AliasTextoBeneficiario
        AliasCategoriaBanco
        ComponentesIgualdadeOrigem()
    }
    class LancamentoConta {
        <<ValueObject>>
        Criar()
    }
    class LancamentoCartao {
        <<ValueObject>>
        Criar()
        PagamentoFaturaAnterior()
        EhPagamentoFaturaAnterior
        EhCompraParcelada
        EhAVista
        PrimeiroMesVencimentoPossivel
    }
    class IdentidadeLancamento {
        <<ValueObject>>
        Unica()
        Composta()
    }
    class SaldoDiario {
        <<ValueObject>>
    }
    class Periodo {
        <<ValueObject>>
    }
    class ChaveDeduplicacao {
        <<ValueObject>>
        CalcularLote(Banco, IdConta ou IdCartao, identidades)
    }
    class ConferenciaSomaPeriodo {
        <<service>>
        Conferir(Extrato, gravadasNoPeriodo, novas)
    }
    class ImportacaoArquivoFactory {
        <<service>>
        Registrar(ContaBancaria, layout, periodo, lidas, importadaEm)
        Registrar(Cartao, cartoesUsuario, importacoesFaturaMes, layout, periodo, VencimentoFatura, lidas, importadaEm)
        ConferirVencimentoFatura(IdUsuario, Banco, VencimentoFatura, cartoesFatura, cartoesUsuario, importacoesFaturaMes)
    }
    class LoteTransacoesContaFactory {
        <<service>>
        Criar(IdUsuario, beneficiarios, categorias, ContaBancaria, ImportacaoExtrato, lancamentos)
    }
    class LoteTransacoesCartaoFactory {
        <<service>>
        Criar(IdUsuario, beneficiarios, categorias, Cartao, ImportacaoFatura, lancamentos)
    }
    class DespesaParceladaFactory {
        <<service>>
        CriarDaFatura(IdUsuario, beneficiarios, categorias, Cartao, Fatura, parceladas)
    }
    class DespesaAdiadaFactory {
        <<service>>
        CriarDaFatura(IdUsuario, beneficiarios, categorias, cartoes, adiadas, VencimentoFatura, transacoesNovas)
    }
    class DespesaParcelada {
        <<AggregateRoot>>
    }
    class DespesaAdiada {
        <<AggregateRoot>>
    }
    class ImportacaoExtrato {
        <<AggregateRoot>>
    }
    class ImportacaoFatura {
        <<AggregateRoot>>
    }
    class TransacaoConta {
        <<AggregateRoot>>
    }
    class TransacaoCartao {
        <<AggregateRoot>>
    }

    Extrato "1" *-- "*" LancamentoContabilizado
    Extrato "1" *-- "*" SaldoDiario
    Extrato *-- Periodo
    LancamentoContabilizado *-- LancamentoConta
    Lancamento <|-- LancamentoConta
    Lancamento <|-- LancamentoCartao
    Lancamento *-- IdentidadeLancamento
    LancamentoCartao *-- "0..1" Parcela
    Fatura "1" *-- "*" LancamentoFatura
    Fatura *-- VencimentoFatura
    LancamentoFatura *-- LancamentoCartao
    CartaoFactory ..> Fatura : um cartão por final
    CartaoFactory ..> Cartao : obtém
    ConferenciaSomaPeriodo ..> Extrato : soma os lançamentos
    ConferenciaSomaPeriodo ..> TransacaoConta : soma as gravadas e as novas
    ImportacaoArquivoFactory ..> ImportacaoExtrato : registra
    ImportacaoArquivoFactory ..> ImportacaoFatura : registra
    LoteTransacoesContaFactory ..> ImportacaoExtrato : liga as transações
    LoteTransacoesContaFactory ..> LancamentoConta : lê
    LoteTransacoesContaFactory ..> ChaveDeduplicacao : calcula pelo lote
    LoteTransacoesContaFactory ..> TransacaoConta : cria
    LoteTransacoesCartaoFactory ..> ImportacaoFatura : liga as transações
    LoteTransacoesCartaoFactory ..> LancamentoCartao : lê
    LoteTransacoesCartaoFactory ..> ChaveDeduplicacao : calcula pelo lote
    LoteTransacoesCartaoFactory ..> TransacaoCartao : cria
    DespesaParceladaFactory ..> LancamentoCartao : lê
    DespesaParceladaFactory ..> DespesaParcelada : cria as que faltam
    DespesaAdiadaFactory ..> TransacaoCartao : lê as novas
    DespesaAdiadaFactory ..> DespesaAdiada : cria as cobradas sem previsão
```

## Serviços de domínio

Puros, sem infraestrutura: recebem os agregados e as listas de que precisam, e quem chama os carrega pelos repositórios. Uma lista com item de outro usuário é erro de quem chama e lança `ArgumentException`.

| Serviço | O que faz |
|---|---|
| `AliasesBeneficiarioPendentes` | Lista os textos de beneficiário das saídas de um arquivo que ainda não são alias de nenhum beneficiário do usuário, um por forma normalizada, para a prévia da importação (`Listar`), e falha enquanto houver algum (`Conferir`, com `ErroBeneficiariosNaoResolvidos`), o que o `LoteTransacoes` usa para recusar o lote. |
| `AliasesCategoriaPendentes` | Lista as categorias do banco de um arquivo que ainda não são alias de nenhuma categoria do usuário, uma por forma normalizada, para a prévia da importação (`Listar`), e falha enquanto houver alguma (`Conferir`, com `ErroCategoriasBancoNaoResolvidas`), o que o `LoteTransacoes` usa para recusar o lote. Olha todo lançamento, inclusive a entrada e o estorno. |
| `BalancoMensalService` | Calcula o `BalancoMensal` de um mês (`Calcular`): a renda líquida atual do usuário e os totais pago e pendente dos pagamentos das despesas que caem nele (`PagamentoDoMes`, pelo `ValorVigenteDoMes`): a despesa do cartão cobrada e não paga entra no pendente pelo valor cobrado. A renda não tem histórico, e despesa sem pagamento no mês lança `ArgumentException`. |
| `BeneficiarioFactory` | Aplica um lote inteiro ou nada de beneficiários novos, com ou sem alias, e aliases para os existentes (`Resolver`), conferindo que cada alias aponta para um beneficiário só entre os dele e os do lote. |
| `CategoriaDespesaFactory` | Cria a categoria Outros do usuário (`CriarOutros`), aplica um lote inteiro ou nada de categorias novas e aliases para as existentes (`Resolver`), conferindo o nome e os aliases entre as categorias dele e as do lote, e renomeia uma categoria (`Renomear`), conferindo o nome entre as dele. |
| `CartaoFactory` | Cria o cartão do usuário, conferindo banco + sufixo entre os cartões dele, ou obtém os cartões dos finais de uma fatura (`ObterDosFinais`), falhando quando falta algum. `ObterDoFinal` acha o cartão de um final, para a prévia da importação. |
| `ContaBancariaFactory` | Acha a conta do extrato entre as do usuário, ou cria uma. |
| `DespesaParceladaFactory` | Cria as despesas parceladas que as compras de uma fatura revelam e que o usuário ainda não tem (`CriarDaFatura`), reconhecendo a mesma compra pela `ChaveCompraParcelada`, com a parcela informada no vencimento da fatura do arquivo, de onde saem também os lançamentos do cartão. Recusa a fatura de outro banco. Só cria, nunca altera. |
| `DespesaAdiadaFactory` | Cria, das compras à vista novas de uma fatura, as despesas adiadas já cobradas e pendentes que nenhuma adiada prevista cobre (`CriarDaFatura`), no vencimento da fatura; cada previsão (`DespesaAdiada.EhPrevisaoDe`) cobre uma compra só, também de outro final da mesma fatura. Recebe só `TransacaoCartao` e recusa a de outra fatura. Só cria, nunca altera: a prevista continua sem cobrança. |
| `VinculoTransacaoService` | Liga uma saída a uma despesa (`Vincular`), conferindo se a transação já é usada (a despesa que a usa vem pela cobrança, quando ela é do cartão, ou pelo pagamento, quando é da conta), se é saída, o tipo da transação, com um `switch` (a `TransacaoConta` ou a `TransacaoCartao`), e, na parcelada, a compra pela `ChaveCompraParcelada`. A simples é paga pela saída da conta, na data da transação; a adiada é cobrada pela compra de qualquer cartão da fatura em que vence (`FaturaCartao`, com os cartões do usuário), e a parcela, pela compra do cartão dela, sem pagar. Beneficiário, janela de data, proximidade de valor e mês da parcela não bloqueiam. Desfaz pelo tipo da transação (`Desvincular`): o cartão tira a cobrança, e a conta, o pagamento. Chamado pelos endpoints de vínculo e de desvínculo e pelas ferramentas MCP `prever_vinculo`, que aplica o vínculo em memória e não grava, e `confirmar_vinculo`, que o refaz e grava depois que o usuário aprova o resumo no cliente. |
| `PagamentoFaturaService` | Paga a fatura com uma saída da conta (`Pagar`): recebe a saída, um cartão, o mês de vencimento, os cartões do usuário, as despesas do mês e as que a saída já pagou, e paga as cobradas e pendentes dos cartões da mesma fatura naquele mês, com a data da saída e o valor cobrado. Recusa a entrada, a saída do cartão, a saída que já paga uma simples (`ErroTransacaoJaVinculada`) ou outra fatura, e a fatura sem nada a pagar. Devolve o `PagamentoFatura`, com as despesas pagas na chamada, o mês de vencimento e o total pago (`Total`, a soma do valor cobrado). Desfaz o pagamento (`Desfazer`): recebe a saída e as despesas que ela pagou, e devolve a pendente as do cartão, com a cobrança preservada. Chamado pelos endpoints de pagar e de desfazer o pagamento da fatura e pelas ferramentas MCP `prever_pagamento_fatura`, que aplica o pagamento em memória e não grava, e `confirmar_pagamento_fatura`, que o refaz e grava depois que o usuário aprova o resumo no cliente. |
| `CandidatosPagamentoFaturaService` | Aponta os candidatos a pagamento de fatura dos meses pedidos (`Apontar`): recebe os meses, os cartões e, dos meses que ele confere (`MesesConferidos`, os pedidos e os vizinhos cujas faturas competem pelas mesmas saídas), as importações de fatura (`ImportacaoFatura`), as transações das faturas (`transacoesFaturas`, de `TransacaoCartao`) e as da conta que podem pagá-las (`saidasConta`, de `TransacaoConta`), as despesas dos meses e as que essas saídas já pagaram, e devolve os `CandidatoPagamentoFatura` únicos, pela regra dos invariantes. Não altera nada. Chamado, pela `CandidatosPagamentoFaturaAppService`, depois do commit das importações da API e das confirmações da importação do MCP (`confirmar_importacao_<layout>`), e pela ferramenta MCP `listar_candidatos_pagamento_fatura`. |
| `EloDocumentoService` | Diz se o único elo entre a transação e o beneficiário da despesa é o documento mascarado (`IdentificaBeneficiarioApenasPeloDocumento`): a transação tem documento e, sem ele, o texto dela não traz o nome nem um alias do beneficiário. Serve à avaliação do agente, para medir o efeito da máscara. |
| `ReaberturaConciliacaoService` | Desfaz em memória, para a avaliação do agente, o vínculo da despesa prevista pela recorrente (`Reabrir`): recebe a despesa e a `TransacaoConciliada` dela; a adiada paga pela fatura volta a pendente antes de perder a cobrança. Quem chama nunca grava. |
| `ConciliacaoParcelasService` | Cobra cada saída parcelada livre, no cartão, na parcela de mesmo número da mesma compra (`Conciliar`), pelo `VinculoTransacaoService`. Entre gêmeas, casa primeiro o valor igual ao projetado e depois a ordem de valor (`EmparelhamentoParcelas`), com desempate pelo id. A transação sem parcela livre conta em `SemParcela` e é tentada de novo na próxima chamada; recebe só `TransacaoCartao`, e entrada, valor zero e transação sem parcela são ignorados. Só vincula: não cria despesa nem altera transação. |
| `AlteracaoCategoriaDespesaService` | Troca a categoria de uma despesa, conferindo que a despesa e a categoria são do mesmo usuário. |
| `DespesaRecorrenteFactory` | Cria a despesa recorrente no crédito (`CriarNoCredito`) ou sem cartão (`CriarSemCartao`), conferindo que não repete beneficiário e descrição de uma recorrente do usuário. |
| `ImportacaoArquivoFactory` | Registra a `ImportacaoExtrato` de uma conta ou a `ImportacaoFatura` de um cartão, com o usuário e o id da própria conta ou do próprio cartão; a do cartão, com o vencimento da fatura, recusada quando a mesma fatura já foi importada com outro vencimento no mesmo mês. |
| `GeracaoDespesasDoMesService` | Gera as despesas de um mês a partir das recorrentes, ligadas a elas: `DespesaSimples` pendente, com o pagamento projetado no dia da ocorrência, ou `DespesaAdiada` com pagamento no vencimento do cartão no mês pedido e a ocorrência no mês da compra que cai nessa fatura (`Cartao.DataOcorrenciaQueVenceEm`). Recebe as despesas do usuário no mês e gera só para as recorrentes que ainda não têm uma, então gerar o mesmo mês de novo não duplica; o índice único `(id_despesa_recorrente, mes_referencia)` é a rede. |
| `LoteTransacoesContaFactory` | Cria as `TransacaoConta` do extrato de uma conta, ligadas à `ImportacaoExtrato` da mesma conta, com as chaves calculadas pela conta, depois das conferências do `LoteTransacoes`. A importação de outra conta lança `ArgumentException`. |
| `LoteTransacoesCartaoFactory` | Cria as `TransacaoCartao` da fatura de um cartão, ligadas à `ImportacaoFatura` do mesmo cartão, com as chaves calculadas pelo cartão e o mês de vencimento da importação, depois das conferências do `LoteTransacoes`. A importação de outro cartão lança `ArgumentException`. |
| `LoteTransacoes` | Interno às duas factories do lote: confere, nesta ordem, que a conta ou o cartão é do usuário, que nenhum id de banco se repete no lote, que todo texto de beneficiário já é alias de um beneficiário do usuário e que toda categoria do banco já é alias de uma categoria dele. |
| `ConferenciaSomaPeriodo` | Confere, antes de gravar, que as transações do período (as já gravadas e as novas) somam o mesmo que os lançamentos do extrato. A divergência é aviso. |

## Portas

| Porta | Agregado |
|---|---|
| `IUsuarioRepository` | `Usuario` |
| `IBeneficiarioRepository` | `Beneficiario` (lista os do usuário atual, obtém um dele) |
| `ICartaoRepository` | `Cartao` (lista os do usuário, obtém um do usuário) |
| `IContaRepository` | `ContaBancaria` (lista as do usuário) |
| `ITransacaoRepository` | `Transacao` (obtém uma pelo id que chega de fora, de qualquer origem, e lista as das duas origens num mês, em ordem de data) |
| `ITransacaoContaRepository` | `TransacaoConta` (adiciona só as de chave nova, conferida nas duas origens, e devolve essas mesmas instâncias; lista as de uma conta num período e as de todas as contas num mês) |
| `ITransacaoCartaoRepository` | `TransacaoCartao` (adiciona só as de chave nova, conferida nas duas origens, e devolve essas mesmas instâncias; lista as com parcela e as trazidas pela fatura que vence num mês) |
| `IImportacaoExtratoRepository` | `ImportacaoExtrato` (adiciona, obtém a mais recente de uma conta) |
| `IImportacaoFaturaRepository` | `ImportacaoFatura` (adiciona, lista as com vencimento num mês, de qualquer cartão) |
| `IDespesaRecorrenteRepository` | `DespesaRecorrente` (lista as do usuário atual) |
| `IDespesaRepository` | `Despesa` (lista as do usuário atual num mês de referência, inclusive a parcelada com parcela nele, lista as parceladas dele, obtém uma pelo id ou pela compra que a cobrou, lista as que uma transação pagou e as que alguma de um conjunto de transações pagou, adiciona as novas; a extensão `ObterQueUsaAsync` escolhe entre as duas buscas pelo tipo da transação) |

## Value objects

Cada value object mora na pasta do agregado dono, mesmo quando outro agregado o usa:

- `Cartoes`: `SufixoCartao`, `DiaVencimentoCartao`, `DiaFechamentoCartao`, `VencimentoFatura` (a data de vencimento de uma fatura: a exata do arquivo, pelo `Criar`, ou a projetada pelo dia do cartão, pelo `Projetado`; um `SimpleValueObject<DateOnly>`, ordenado pela data, que a `Fatura`, a `ImportacaoFatura`, o `Cartao.ConferirVencimento` e as factories da adiada e da parcelada recebem no lugar da data solta; a janela de pagamento, `AceitaPagamentoEm`, vai de `DiasAntesVencimento` a `DiasDepoisVencimento` em torno da data, o `MesesVencimentoFaturasPagaveisEm` parte das saídas de um período e dá os meses de vencimento das faturas que elas podem ter pago, e o `MesesPagamentoFaturasVencendoEm` faz o caminho contrário, da fatura que vence num mês aos meses em que podem estar as saídas que a pagaram, e o `MesesVencimentoFaturasConcorrentes` junta os dois: os meses das faturas que disputam as saídas da fatura de um mês) e `FaturaCartao` (os cartões que constam na mesma fatura, o banco, que o layout define na fatura importada, e o vencimento dela; a igualdade não depende da ordem dos cartões) e `FaturaCartaoAberta` (a fatura que uma importação trouxe, com o vencimento real e o total positivo que ela cobra, à espera da saída que a paga).
- `Contas`: `SufixoConta` e o SmartEnum `TipoConta`.
- `Despesas`: `DiaOcorrenciaRecorrente`, `Pagamento` (valores projetado e efetivo, `StatusPagamento`, data projetada, sempre presente, e efetiva, o mês de referência, que é o da data projetada e não muda ao pagar nem ao reabrir, e a transação que o pagou; o `CK_despesas_pagamento_mes` e o `CK_parcelas_despesa_pagamento_mes` repetem o mês no banco), `Cobranca` (a compra do cartão que cobrou a despesa adiada ou a parcela e o valor que ela fixou; os CHECKs fazem as duas colunas andarem juntas, só na adiada e na parcela, e exigem a cobrança na despesa do cartão paga por transação), `ChaveCompraParcelada`, `ParcelaDaCompra` (a chave e o número, que agrupam a conciliação), `CandidatoPagamentoFatura` (a saída, pelo id, e a `FaturaCartaoAberta` que ela paga, que só o `CandidatosPagamentoFaturaService` monta) e os SmartEnums `FormaPagamento` e `StatusPagamento`.
- `Sugestoes`: `SugestaoVinculo` (a despesa que o agente de conciliação sugere para uma transação sem vínculo, pelos ids, com o SmartEnum `NivelConfianca`, `Baixa`, `Media` e `Alta`, em ordem, os `CriterioSugestao` que pesaram, `Beneficiario`, `AliasExtrato`, `Valor` e `Data`, ao menos um e sem repetição, e o motivo; só o `Criar` a monta, e sugerir não vincula). A pasta é própria porque ainda não há agregado dono: a sugestão não é gravada.
- `Importacoes`: `Extrato`, `LancamentoContabilizado`, `Fatura`, `LancamentoFatura`, `SaldoDiario` e o SmartEnum `LayoutArquivoImportacao`, com os grupos `Extratos`, dividido em `ExtratosContaNoArquivo` e `ExtratosContaInformada` (o usuário informa o sufixo, numa rota própria do layout), e `Faturas`, dividido em `FaturasVencimentoNoArquivo` e `FaturasVencimentoInformado` (o usuário informa o vencimento, que o arquivo não traz). Os dois grupos dividem a lista dos layouts, e cada um é dividido pelos seus subgrupos, sem sobra nem repetição.
- `Transacoes`: o `Lancamento` abstrato, com o `LancamentoConta` e o `LancamentoCartao`, `Parcela`, `IdentidadeLancamento` e `ChaveDeduplicacao` (o `CalcularLote` e o `Calcular` têm uma sobrecarga pelo `IdConta` e outra pelo `IdCartao`, e o texto canônico leva o rótulo `conta` ou `cartao`).

Em `Shared/ValueObjects` ficam só os conceitos sem dono: `Reais` (com sinal, e o zero sempre sem sinal) e `ReaisPositivo` para dinheiro; `TextoObrigatorio`; `Periodo`, um intervalo de dias com o início e o fim inclusos, como os dias que um arquivo importado cobre, que se amplia alguns dias para cada lado (`Ampliado`); `MesReferencia`, o calendário do balanço, nos anos de 1 a 9999 que o `DateOnly` representa, que avança e recua vários meses de uma vez (`Posterior(meses)` e `Anterior(meses)`), dá os dias dele (`Periodo`), lista os meses que um período toca (`Entre`) e se compara com `<`, `<=`, `>` e `>=`; `BalancoMensal`, o balanço de um mês, com a renda líquida, os totais pago e pendente (`ReaisPositivo`) e o `SaldoPrevisto`, a renda menos os dois, que só o `BalancoMensalService` monta; `DiaValidoEmTodoMes`, a base dos dias de 1 a 28 que o `MesReferencia` aceita (o `DiaVencimentoCartao` só vai até o 24); o SmartEnum `Banco` (código COMPE); `TextoNormalizado`, a forma de um texto usada para comparar (aparado, espaços juntos, sem acentos, em maiúsculas), que o `Alias` e o nome da `CategoriaDespesa` usam, e cujo `Contem` diz se um traz o outro; `Alias`, um texto do arquivo com o original, para exibir, e o normalizado, que decide a igualdade; `Alfanumerico`, só as letras e os dígitos ASCII de um texto; `DocumentoMascarado`, um texto do banco com os CPFs e CNPJs de verificadores válidos mascarados parcialmente (o CPF com os dígitos 4 a 8, `***.456.78*-**`, e o CNPJ com a raiz, `12.345.678/****-**`) e o CPF já mascarado pelo banco (`***.456.789-**`) normalizado para o mesmo formato, e que diz se tem letra ou dígito; o `TemDocumento` e o `SemDocumentos` reconhecem e tiram os documentos já mascarados, para a `Transacao` (`TemDocumento`, `DescricaoEContraparteSemDocumentos`) e o `Beneficiario` (`NomesSemDocumentos()`) serem comparados sem eles; e o `Documento` abstrato, com o `Cpf` e o `Cnpj`.

- **Documento**: guardado sem a máscara e em maiúsculas, com os dígitos verificadores conferidos (módulo 11). O `Documento.Criar` escolhe pelo tamanho: 11 caracteres é `Cpf`, e 14 é `Cnpj`. O `Cnpj` segue a regra alfanumérica vigente desde julho de 2026, e o CNPJ só numérico é um caso particular dela. As mensagens de falha não repetem o número. O `Cpf` e o `Cnpj` servem ao `DocumentoMascarado`, que só mascara os documentos de verificadores válidos. Os leitores mantêm os documentos na descrição e na contraparte, que são gravadas e exibidas assim; a máscara é aplicada ao que sair rumo ao modelo.
