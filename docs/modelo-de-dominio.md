# Modelo de domínio

Retrato do `src/ControleFinanceiro.Domain`: agregados, entidades, value objects e como se referenciam. Mostra o que é estável e o código não mostra de uma vez: a estrutura, as relações, as invariantes, as regras entre agregados e o vocabulário. Os membros de cada tipo ficam no código, com o `<summary>` XML: as classes do diagrama não os listam, e o texto não os repete. **Quem muda a estrutura, uma relação, uma invariante ou uma regra entre agregados atualiza este arquivo no mesmo PR**; membro novo não pede. O `revisor-dominio` cobra.

Legenda:

- `<<AggregateRoot>>`: raiz de agregado, carregada e gravada inteira pelo seu repositório.
- `<<Entity>>`: entidade interna de um agregado, só alcançada pela raiz.
- `<<ValueObject>>` e `<<SmartEnum>>`: sem identidade, comparados pelo valor.
- `*--` composição (faz parte do agregado); `..>` referência por id a outro agregado; `--|>` herança.
- Ids são structs Vogen sobre `Guid` (`IdUsuario`, `IdDespesa`…), gerados com `FromNewVersion7Guid`. A única exceção é a despesa que nasce da recorrente, com o id calculado da recorrente e do mês (`IdDespesa.DaRecorrente`).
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
        class ColecaoUsuario {
            <<FirstClassCollection, abstract>>
        }
    }

    namespace Cartoes {
        class Cartao {
            <<AggregateRoot>>
        }
        class CartoesUsuario {
            <<FirstClassCollection>>
        }
        class CicloFatura {
            <<ValueObject>>
        }
        class PapelCartao {
            <<SmartEnum>>
        }
        class VencimentoFatura {
            <<ValueObject>>
        }
        class FaturaCartao {
            <<ValueObject>>
        }
        class FaturaCartaoAberta {
            <<ValueObject>>
        }
        class CicloFaturaCartaoAlteradoEvent {
            <<DomainEvent>>
        }
    }

    namespace Contas {
        class ContaBancaria {
            <<AggregateRoot>>
        }
        class ContasUsuario {
            <<FirstClassCollection>>
        }
    }

    namespace Despesas {
        class DespesaRecorrente {
            <<AggregateRoot>>
        }
        class CategoriaRecorrenteAlteradaEvent {
            <<DomainEvent>>
        }
        class DespesaRecorrenteCadastradaEvent {
            <<DomainEvent>>
        }
        class InicioRecorrenteAlteradoEvent {
            <<DomainEvent>>
        }
        class MargemRecorrenteAlteradaEvent {
            <<DomainEvent>>
        }
        class ValorRecorrenteAlteradoEvent {
            <<DomainEvent>>
        }
        class Despesa {
            <<AggregateRoot, abstract>>
        }
        class DespesaInteira {
            <<abstract>>
        }
        class DespesaSimples
        class IDespesaDoCartao {
            <<interface>>
        }
        class DespesaAdiada
        class DespesaParcelada
        class ParcelaDespesa {
            <<Entity>>
        }
        class Pagamento {
            <<ValueObject>>
        }
        class Cobranca {
            <<ValueObject>>
        }
        class VinculoDesfeito {
            <<ValueObject>>
        }
        class VinculoAutomatico {
            <<ValueObject>>
        }
        class ChaveCompraParcelada {
            <<ValueObject>>
        }
        class ParcelaDaCompra {
            <<ValueObject>>
        }
        class CandidatoPagamentoFatura {
            <<ValueObject>>
        }
    }

    namespace Sugestoes {
        class SugestaoVinculo {
            <<ValueObject>>
        }
    }

    namespace Beneficiarios {
        class Beneficiario {
            <<AggregateRoot>>
        }
        class BeneficiariosUsuario {
            <<FirstClassCollection>>
        }
        class AliasBeneficiario {
            <<ValueObject>>
        }
        class PendenciaBeneficiario {
            <<ValueObject>>
        }
        class AliasBeneficiarioAdicionadoEvent {
            <<DomainEvent>>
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
        }
        class CategoriasUsuario {
            <<FirstClassCollection>>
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
        }
        class TransacaoConta
        class TransacaoCartao
        class Contraparte {
            <<ValueObject>>
        }
        class Parcela {
            <<ValueObject>>
        }
    }

    namespace PagamentosFatura {
        class PagamentoFatura {
            <<AggregateRoot>>
        }
        class PagamentosFaturas {
            <<FirstClassCollection>>
        }
        class CartaoFaturaPaga {
            <<ValueObject>>
        }
    }

    namespace Transferencias {
        class TransferenciaPropria {
            <<AggregateRoot>>
        }
        class TransferenciasProprias {
            <<FirstClassCollection>>
        }
        class CandidatoTransferenciaPropria {
            <<ValueObject>>
        }
        class ParTransferenciaPropria {
            <<ValueObject>>
        }
        class EvidenciaContaPropria {
            <<SmartEnum>>
        }
        class ProvaTransferenciaPropria {
            <<ValueObject>>
        }
        class ParesTransferenciaPropriaConclusivos {
            <<FirstClassCollection>>
        }
    }

    namespace Empresas {
        class Empresa {
            <<AggregateRoot>>
        }
        class EmpresasUsuario {
            <<FirstClassCollection>>
        }
        class AliasEmpresa {
            <<ValueObject>>
        }
        class DevolucaoAporte {
            <<ValueObject>>
        }
        class MovimentoEmpresa {
            <<ValueObject>>
        }
        class TipoMovimentoEmpresa {
            <<SmartEnum>>
        }
    }

    namespace Importacoes {
        class Importacao {
            <<AggregateRoot, abstract>>
        }
        class ImportacaoExtrato
        class ImportacaoFatura
        class ExtratoContaImportadoEvent {
            <<DomainEvent>>
        }
        class FaturaCartaoImportadaEvent {
            <<DomainEvent>>
        }
    }

    Usuario "1" *-- "*" DescontoSalarial
    ColecaoUsuario ..> Usuario : IdUsuario
    ColecaoUsuario <|-- CartoesUsuario
    ColecaoUsuario <|-- ContasUsuario
    ColecaoUsuario <|-- BeneficiariosUsuario
    ColecaoUsuario <|-- CategoriasUsuario
    ColecaoUsuario <|-- PagamentosFaturas
    ColecaoUsuario <|-- TransferenciasProprias
    ColecaoUsuario <|-- EmpresasUsuario
    Cartao ..> Usuario : IdUsuario
    Cartao *-- CicloFatura
    Cartao *-- PapelCartao
    Cartao ..> CicloFaturaCartaoAlteradoEvent : registra
    CartoesUsuario o-- Cartao : todos do usuário
    ContaBancaria ..> Usuario : IdUsuario
    ContasUsuario o-- ContaBancaria : todas do usuário

    DespesaRecorrente ..> Usuario : IdUsuario
    DespesaRecorrente ..> Cartao : IdCartao (só no crédito)
    DespesaRecorrente ..> Beneficiario : IdBeneficiario
    DespesaRecorrente ..> CategoriaDespesa : IdCategoria
    DespesaRecorrente ..> CategoriaRecorrenteAlteradaEvent : registra
    DespesaRecorrente ..> DespesaRecorrenteCadastradaEvent : registra
    DespesaRecorrente ..> InicioRecorrenteAlteradoEvent : registra
    DespesaRecorrente ..> MargemRecorrenteAlteradaEvent : registra
    DespesaRecorrente ..> ValorRecorrenteAlteradoEvent : registra

    Despesa <|-- DespesaInteira
    Despesa <|-- DespesaParcelada
    DespesaInteira <|-- DespesaSimples
    DespesaInteira <|-- DespesaAdiada
    IDespesaDoCartao <|.. DespesaAdiada
    IDespesaDoCartao <|.. DespesaParcelada
    FaturaCartao ..> Cartao : IdCartao (os da mesma fatura)
    FaturaCartao *-- VencimentoFatura
    CandidatoPagamentoFatura *-- FaturaCartaoAberta
    FaturaCartaoAberta *-- FaturaCartao
    FaturaCartaoAberta *-- VencimentoFatura : o vencimento real
    FaturaCartao ..> TransacaoCartao : CalcularTotal
    FaturaCartao ..> ImportacaoFatura : FoiImportadaNoMes
    CandidatoPagamentoFatura ..> TransacaoConta : IdSaida
    DespesaParcelada "1" *-- "*" ParcelaDespesa
    DespesaInteira *-- Pagamento
    ParcelaDespesa *-- Pagamento
    DespesaAdiada *-- "0..1" Cobranca
    ParcelaDespesa *-- "0..1" Cobranca
    Despesa *-- "*" VinculoDesfeito
    Despesa *-- "*" VinculoAutomatico
    Despesa ..> Usuario : IdUsuario
    Despesa ..> Beneficiario : IdBeneficiario
    Despesa ..> CategoriaDespesa : IdCategoria (opcional)
    Despesa ..> DespesaRecorrente : IdDespesaRecorrente (quando nasce de uma ou é ligada a ela)
    DespesaAdiada ..> Cartao : IdCartao
    DespesaParcelada ..> Cartao : IdCartao
    DespesaParcelada ..> ChaveCompraParcelada : EhDaCompra
    DespesaParcelada ..> ParcelaDaCompra : ObterParcelaSemCobranca
    ChaveCompraParcelada ..> Cartao : IdCartao
    ParcelaDaCompra *-- ChaveCompraParcelada
    ParcelaDaCompra ..> TransacaoCartao : DaTransacao
    ChaveCompraParcelada ..> TransacaoCartao : DaTransacao
    ChaveCompraParcelada ..> Beneficiario : IdBeneficiario
    Despesa ..> TransacaoConta : IdTransacao (no Pagamento, o débito que pagou a simples)
    Cobranca ..> TransacaoCartao : IdTransacao (a compra do cartão), IdTransacaoEstorno (a entrada que a devolveu)
    VinculoDesfeito ..> Transacao : IdTransacao (a que deixou de estar vinculada à despesa)
    VinculoAutomatico ..> Transacao : IdTransacao (a que o agente vinculou à despesa)
    SugestaoVinculo ..> Transacao : IdTransacao (a saída sem vínculo)
    SugestaoVinculo ..> Despesa : IdDespesa (a pendente sugerida e as alternativas)

    Beneficiario "1" *-- "*" AliasBeneficiario
    AliasBeneficiario *-- Alias
    AliasBeneficiario ..> Usuario : IdUsuario
    Beneficiario ..> Usuario : IdUsuario
    Beneficiario ..> CategoriaDespesa : IdCategoria (opcional)
    Beneficiario ..> AliasBeneficiarioAdicionadoEvent : registra
    BeneficiariosUsuario o-- Beneficiario : todos do usuário
    CategoriaDespesa "1" *-- "*" AliasCategoria
    AliasCategoria *-- Alias
    AliasCategoria ..> Usuario : IdUsuario
    CategoriaDespesa ..> Usuario : IdUsuario
    CategoriasUsuario o-- CategoriaDespesa : todas do usuário

    Transacao <|-- TransacaoConta
    Transacao <|-- TransacaoCartao
    Transacao *-- "1" Contraparte
    TransacaoCartao *-- "0..1" Parcela
    Transacao ..> Usuario : IdUsuario
    Transacao ..> Importacao : IdImportacao
    TransacaoConta ..> ContaBancaria : IdConta
    TransacaoCartao ..> Cartao : IdCartao
    TransacaoCartao ..> FaturaCartao : CompoeTotalFatura
    PagamentoFatura ..> Usuario : IdUsuario
    PagamentoFatura ..> TransacaoConta : IdSaida
    PagamentoFatura *-- "1..*" CartaoFaturaPaga
    CartaoFaturaPaga ..> Cartao : IdCartao
    PagamentosFaturas o-- PagamentoFatura : todos do usuário
    PagamentosFaturas ..> FaturaCartao : Registrar, FaturaEstaPaga
    TransferenciaPropria ..> Usuario : IdUsuario
    TransferenciaPropria ..> TransacaoConta : IdSaida, IdEntrada
    TransferenciasProprias o-- TransferenciaPropria : todas do usuário
    TransferenciasProprias ..> CandidatoTransferenciaPropria : RegistrarConclusivas
    TransferenciaPropria ..> ParTransferenciaPropria : Par
    CandidatoTransferenciaPropria *-- ParTransferenciaPropria
    CandidatoTransferenciaPropria *-- ProvaTransferenciaPropria
    ProvaTransferenciaPropria *-- EvidenciaContaPropria : da saída e da entrada
    Contraparte ..> EvidenciaContaPropria : ObterEvidenciaContaPropria
    ParesTransferenciaPropriaConclusivos o-- TransacaoConta : pares de saída e entrada
    ParesTransferenciaPropriaConclusivos ..> ProvaTransferenciaPropria
    CandidatoTransferenciaPropria ..> Usuario : IdUsuario
    ParTransferenciaPropria ..> TransacaoConta : IdSaida, IdEntrada
    Empresa *-- "1..*" AliasEmpresa
    Empresa *-- "*" DevolucaoAporte
    Empresa ..> Usuario : IdUsuario
    EmpresasUsuario o-- Empresa : todas do usuário
    DevolucaoAporte ..> TransacaoConta : IdTransacao (a entrada marcada)
    MovimentoEmpresa *-- TipoMovimentoEmpresa
    MovimentoEmpresa ..> Empresa : IdEmpresa
    MovimentoEmpresa ..> TransacaoConta : IdTransacao
    Importacao <|-- ImportacaoExtrato
    Importacao <|-- ImportacaoFatura
    ImportacaoExtrato ..> ContaBancaria : IdConta
    ImportacaoExtrato ..> ExtratoContaImportadoEvent : registra
    ImportacaoFatura ..> Cartao : IdCartao
    ImportacaoFatura *-- VencimentoFatura
    ImportacaoFatura ..> FaturaCartao : TemOutroVencimentoNoMesmoMes, VencimentoImportado
    ImportacaoFatura ..> FaturaCartaoImportadaEvent : registra
    Importacao ..> Usuario : IdUsuario
```

### Invariantes que valem saber

- **Usuario**: `RendaLiquida` = renda bruta − descontos.
- **Cartao**: um por banco + sufixo em cada usuário. Só nasce pela `CartoesUsuario`, a coleção de todos os cartões do usuário, que o repositório devolve já conferida (todos do usuário, no máximo um por banco e final e no máximo um principal por banco): o `Criar` falha com `ErroCartaoJaCadastrado`, o `AlterarPapel` troca o papel, e o cartão que vira principal substitui o principal vigente do banco, e o `ObterOuCriarCartoesFatura` devolve os cartões da importação de uma fatura (`CartoesFatura`), criando os que faltam (ver "Cartões da fonte" abaixo). Os cartões que a coleção cria ficam em `Criados`, para quem a usa gravá-los. O papel (`PapelCartao`: a classificar, principal, adicional, virtual ou substituído) diz qual cartão do banco é o principal vigente, o dono do pagamento da fatura anterior, e a origem dele (`OrigemPapelCartao`) diz se veio da fonte ou do usuário: o papel que o usuário escolheu a importação não muda. O ciclo (`CicloFatura`, o dia de vencimento e o de fechamento) sempre existe, com a origem (`OrigemCicloFatura`): o `Padrao` (vencimento no dia 1 e fechamento no dia 25), o `OpenFinance`, estimado das faturas pelo `CicloFatura.Estimar` quando a importação cria o cartão, ou o `Usuario`, do cadastro e da alteração. Quem precisa dos cartões do usuário recebe a coleção, e não uma lista solta. O índice único da tabela e a exclusion constraint do principal são a rede para duas requisições ao mesmo tempo. O dia de vencimento e o de fechamento são obrigatórios, sem regra entre eles. Os dois podem ser alterados depois, pelo `CartoesUsuario.AlterarCicloFatura`, que leva o ciclo novo a todos os finais da mesma fatura, cada um com a origem `Usuario`; as despesas deles que nenhuma fatura importada trouxe passam a seguir os dias novos (ver "As despesas do cartão seguem o ciclo corrigido" abaixo). O dia de vencimento e o de fechamento vão de 1 a 31; no mês que não tem o dia de vencimento, a fatura projetada vence no último dia dele. Risco aceito: o banco empurra o vencimento que cai em fim de semana ou feriado, e o do fim do mês pode ir para o mês seguinte e colidir com a fatura desse mês. A compra importada é da fatura que a trouxe (`TransacaoCartao.MesVencimentoFatura`), e não de um cálculo pela data dela. Os dias do cartão servem ao que ainda não foi importado: o `DataOcorrenciaQueVenceEm` dá a data da compra que vence num mês pedido, para a previsão das recorrentes, e o `ObterVencimentoNoMes`, o vencimento projetado da fatura do mês. O `ConferirVencimento` confere o vencimento de uma fatura importada com o ciclo cadastrado: ele cai do dia de vencimento até 4 dias corridos depois (`ToleranciaDiasVencimento`), e, fora disso, falha com um aviso que não impede a importação. Limitação aceita: a previsão das recorrentes não sabe do fechamento que o banco empurra, e a compra prevista para esses dias pode sair na fatura vizinha, até a compra real ser vinculada a ela.
- **ContaBancaria**: uma por banco + sufixo em cada usuário, com o apelido padrão "&lt;tipo&gt; &lt;banco&gt; final &lt;sufixo&gt;". Só nasce pela `ContasUsuario`, a coleção de todas as contas do usuário, que o repositório devolve já conferida (todas do usuário e no máximo uma por banco e final), e a conta criada entra nela: o `Criar` falha com `ErroContaJaCadastrada` quando já há conta no banco com o final, de qualquer tipo, e o `ObterOuCriar` devolve a conta de um extrato ou cria uma com o banco, o tipo e o final dele e o apelido padrão, e diz no `ContaObtida` se a criou; falha com `ErroContaDeOutroTipo` quando a conta existe com outro tipo. A conta nasce no cadastro ou na importação do extrato. O índice único da tabela é a rede para duas requisições ao mesmo tempo.
- **Beneficiario**: quem recebeu o dinheiro de uma saída, reconhecido na transação só pelos aliases, nunca pelo nome. Pode nascer sem alias (cadastro manual, sem transação). Cada alias aponta para um beneficiário só em cada usuário: o beneficiário só nasce e só ganha alias pela `BeneficiariosUsuario`, a coleção de todos os beneficiários do usuário, que o repositório devolve já conferida (todos do usuário e cada alias num só): o `Resolver` aplica um lote inteiro ou nada (`BeneficiarioNovo`, com ou sem alias, e `AliasBeneficiarioExistente`) e falha com `ErroAliasBeneficiarioJaAtribuido`. O nome não é único: o usuário o escolhe livremente. O índice único `(id_usuario, texto_normalizado)` é a rede, e por isso o `AliasBeneficiario` guarda o `IdUsuario`. Renomear e remover alias não passam pela coleção, porque não quebram a unicidade. Pode ter uma categoria, do mesmo usuário, que ele define, troca ou desassocia: é a do que foi pago ao beneficiário e não tem categoria própria. Desassociá-la não exclui a categoria. Cada alias acrescentado registra o `AliasBeneficiarioAdicionadoEvent` (em `Beneficiarios/Eventos/`, com o usuário, o beneficiário e o texto original do alias, porque o serializador não monta o `Alias`), no beneficiário novo e no existente; o alias que ele já tinha não registra. Os textos das transações que ainda não são alias formam a fila de pendências, a `PendenciaBeneficiario` (o texto normalizado, quantas saídas o trazem e a data da mais recente), derivada das transações gravadas, sem tabela própria. A saída numa transferência própria vigente fica fora da fila, porque quem a recebeu foi o usuário.
- **CategoriaDespesa**: categoria de despesa do usuário. Os aliases são as categorias do banco que ele associou a ela; a busca casa só com eles, nunca com o nome. O nome é único em cada usuário, comparado sem caixa, acentos e espaços repetidos, e cada alias aponta para uma categoria só. A categoria só nasce (fora a `Outros`), só ganha alias e só é renomeada pela `CategoriasUsuario`, a coleção de todas as categorias do usuário, que o repositório devolve já conferida (todas do usuário e cada alias numa só): o `Resolver` aplica um lote inteiro ou nada (categorias novas, com ou sem alias, e aliases para as existentes) e falha com `ErroCategoriaJaCadastrada` ou `ErroAliasCategoriaJaAtribuido`, e o `Renomear` falha com `ErroCategoriaJaCadastrada`. O índice único `(id_usuario, texto_normalizado)` dos aliases é a rede. O nome não tem rede no banco, e duas requisições ao mesmo tempo podem gravá-lo repetido: a coleção o aceita na leitura, para o usuário consertar o cadastro renomeando uma das categorias. Todo usuário tem a categoria `Outros` (`CategoriaDespesa.NomeOutros`), criada junto com ele pela `CategoriaDespesa.CriarOutros`, no agregado, porque o usuário novo ainda não tem coleção: é achada pelo nome, então não pode ser renomeada (`ErroCategoriaOutrosNaoRenomeavel`). Remover alias não passa pela coleção, porque não quebra a unicidade.
- **DespesaRecorrente**: beneficiário e categoria obrigatórios; cartão obrigatório no crédito e proibido nas outras formas. Só nasce pela `DespesaRecorrenteFactory`, com uma entrada por forma de pagamento (`CriarNoCredito`, com o `Cartao`, e `CriarSemCartao`), que recebe o beneficiário, a categoria e o cartão do usuário e as recorrentes dele: falha com `ErroDespesaRecorrenteJaCadastrada` quando ele já tem uma do mesmo beneficiário com a mesma descrição, sem contar caixa, acentos e espaços repetidos. A margem de valor (`MargemValor`), obrigatória, diz quanto o valor de uma compra pode se afastar do valor cadastrado e ainda ser próximo dele (`ValorEstaProximoDe`). O domínio não fixa a porcentagem: ela vem do cadastro ou, sem ela, da configuração da API, e é copiada para a recorrente, então mudar a configuração só vale para as próximas. A de uma recorrente que já existe muda pelo `AlterarMargemValor`. O valor, maior que zero (o `CK_despesas_recorrentes_valor` repete o limite no banco), é um só, sem vigência por mês, e muda pelo `AlterarValor`: o novo vale para toda despesa ainda só prevista, inclusive a dos meses passados, e a gravada mantém o dela. Limitação aceita: a despesa que nasceu da previsão e teve o vínculo desfeito continua gravada, com o valor que a recorrente tinha ao gravá-la, até ser vinculada de novo, quando passa a contar o da transação. O mês de início (`MesInicioRecorrente`), obrigatório, é o primeiro mês de referência em que ela vale: no crédito, o do vencimento da fatura, e não o da compra. Ele muda pelo `AlteracaoInicioRecorrenteService`, e nenhuma despesa gravada dela pode ficar antes do início novo. A categoria é uma só e vale para todas as despesas dela, de qualquer mês. Ela muda pelo `AlteracaoCategoriaRecorrenteService`, e informá-la, mesmo igual à atual, registra o `CategoriaRecorrenteAlteradaEvent` (em `Despesas/Eventos/`, só com o usuário e a recorrente): o worker leva a categoria atual da recorrente às despesas gravadas dela, inclusive as pagas e as compras ligadas, e até lá elas mostram a anterior. Ela registra também o `DespesaRecorrenteCadastradaEvent`, ao nascer, o `InicioRecorrenteAlteradoEvent`, o `MargemRecorrenteAlteradaEvent` e o `ValorRecorrenteAlteradoEvent`, quando o início, a margem ou o valor mudam: o worker liga às recorrentes as compras das faturas já importadas (`LigacaoRecorrenteService.LigarCompras`). A ligação roda também depois da fatura importada, do alias novo e do ciclo corrigido, sempre depois de registrar os estornos das faturas importadas, e até lá a compra aparece como avulsa.
- **Conciliação e vínculo**: conciliação é o processo de casar o extrato com as despesas; vínculo é o par de uma transação com a despesa que ela pagou ou cobrou, que esse processo cria. A conciliação automática vincula as parcelas pelo outbox, e a da despesa prevista pela recorrente espera o vínculo que o agente sugere e o usuário confirma, ou que o próprio agente grava quando a sugestão atinge o limiar (o **vínculo automático**, abaixo). O que o usuário faz é o vínculo **confirmado**, mesmo sem sugestão. O automático, o das parcelas e o da despesa lançada avulsa não contam como confirmados, e a avaliação do agente só reabre e só compara os confirmados.
- **Vínculo automático**: o vínculo que o agente faz sem perguntar ao usuário. Não se confunde com a conciliação automática das parcelas, que é determinística, não tem confiança nem critérios e não deixa registro. Ele nasce pelo `VinculoAutomaticoService`, chamado pela ferramenta `vincular_automaticamente` do servidor MCP; a API não o cria. A confiança é declarada pelo agente, então o vínculo passa por uma trava objetiva: o texto da saída é um alias do beneficiário da despesa (`ErroBeneficiarioNaoIdentificado`), a despesa aguarda vínculo no mês da despesa que a transação pagaria ou cobraria (`Transacao.MesDespesa`: o da data na conta, o do vencimento da fatura no cartão; `ErroDespesaNaoAguardaVinculo`), e o par é único nesse mês, sem outra saída livre que identifique o beneficiário (a que está numa transferência própria não conta como livre) e sem outra despesa pendente dele (`ErroVinculoAmbiguo`). O valor diferente do projetado não bloqueia, porque a despesa fixa varia, e o par que o usuário desfez não é refeito. A despesa guarda o registro (`VinculosAutomaticos`), com a confiança, os critérios e o momento, sem o motivo escrito pelo modelo, que é texto livre e pode repetir o extrato. Desfazer o vínculo mantém o registro, para o erro do agente poder ser medido; vincular o par à mão o remove, porque a decisão passa a ser do usuário. Sem registro, não foi o agente que vinculou: foi o usuário, a conciliação automática ou a importação que já criou a despesa cobrada. Limitações aceitas: a saída cujo texto não traz um alias do beneficiário não conta na conferência do par único; e a despesa que a transação paga ou cobra noutro mês, como a paga na virada dele ou a parcela de um fechamento deslocado por feriado, fica para o usuário.
- **Despesas**: datas sem hora nem fuso (`DateOnly`). Beneficiário obrigatório e categoria opcional (a fatura do Mercado Pago não traz categoria), que pode ser trocada depois, mas não removida. A da despesa com recorrente é a da recorrente e só se troca nela (`ErroCategoriaDefinidaRecorrente`). A categoria que vale para a despesa (`CategoriaVigenteService`) é a própria, que inclui a da recorrente, e, sem ela, a do beneficiário; na parcelada, é a mesma em todas as parcelas. Ela é resolvida na leitura, e nada é gravado na despesa: assim, a própria não se confunde com a do beneficiário, e definir, trocar ou desassociar a do beneficiário vale também para as despesas já gravadas. A despesa que nasce de uma recorrente guarda o `IdDespesaRecorrente`. A adiada que a fatura trouxe também pode ser ligada a uma recorrente depois de criada: ganha o `IdDespesaRecorrente` e a `LigacaoRecorrente` vigente, assume a categoria da recorrente, e o resto dela fica como está. A ligação sem dúvida é automática (`LigacaoRecorrenteService`), e a que ficou em dúvida o usuário confirma, compra a compra (`ConfirmacaoLigacaoRecorrenteService`). O usuário pode desfazer a ligação (`DespesaAdiada.DesfazerLigacaoRecorrente`), também com a fatura já paga: a despesa perde a recorrente e mantém a categoria, que continua valendo como própria, à frente da do beneficiário, e a ligação fica registrada como desfeita e não é refeita sozinha com nenhuma recorrente: só o usuário a refaz, confirmando-a. Desfazer o vínculo da compra não desfaz a ligação: a despesa volta a aguardar vínculo, ainda ligada, e o vínculo refeito continua fora da conciliação. "Ligação" é da despesa com a recorrente, e "vínculo", da transação com a despesa: a ligação confirmada não é um vínculo confirmado. Há três formas:
  - a `DespesaSimples` não aceita crédito: nasce paga no dia em que ocorre, quando lançada avulsa, ou pendente, com o pagamento projetado para esse dia, quando nasce da recorrente;
  - a `DespesaAdiada` é sempre crédito, guarda o `IdCartao` e tem o pagamento pendente no mês de vencimento da fatura em que a ocorrência cai, no dia de vencimento do cartão;
  - a `DespesaParcelada` é sempre crédito, só nasce pela `DespesaParceladaFactory`, guarda o `IdCartao` e tem uma `ParcelaDespesa` por mês consecutivo, de 1 ao total, todas com o mesmo valor: as anteriores à parcela informada nascem pagas, e as demais, pendentes. A `ParcelaDespesa` só é criada pela raiz.

  O mês de referência mora no `Pagamento`: o da inteira é o dela, e cada parcela tem o seu. O valor que vale para o mês é o efetivo quando pago, o cobrado quando a fatura o cobrou, senão o projetado. A despesa aguarda vínculo no mês quando o pagamento dele está pendente e nenhuma compra do cartão o cobrou: a cobrada, pendente só da fatura, já tem a dela. O pagamento está pendente, pago, estornado ou cancelado: o estornado é só da despesa do cartão, e o cancelado, só da parcela; nenhum dos dois é gasto, e ficam fora do balanço. Só a que nasce da recorrente passa pela conciliação da despesa prevista, pelo vínculo confirmado ou pelo automático; a avulsa vinculada depois, a ligada à recorrente depois de criada, mesmo pelo usuário, porque a compra já a cobrou ao nascer e a descrição e o valor dela são os da própria compra, e as parcelas, que a conciliação automática vincula, ficam fora dela. A avaliação do agente lê o mês como se o vínculo que o usuário fez nessa conciliação não existisse, em memória, pelo `Despesa.ReabrirVinculo`; quem chama nunca grava. O vínculo automático fica como está, fora do gabarito e das listagens da avaliação, para o agente não ser medido contra as próprias decisões.
- **Cobrança e pagamento**: só a despesa muda, e a `Transacao` é apenas lida; a cobrança e o pagamento da simples só nascem e só se desfazem pelo `VinculoTransacaoService` (a reabertura da avaliação os desfaz só em memória), e o pagamento da despesa do cartão vem do pagamento da fatura dela, registrado pelo `PagamentoFaturaService` e calculado na leitura (`PagamentoDespesaMesService`). A `DespesaSimples` é paga pela própria saída da conta: o `Pagamento` guarda a transação (`IdTransacao`), a data e o valor efetivos. Na despesa do cartão há dois fatos: a **cobrança**, a compra lançada na fatura, que vincula a transação do cartão à `DespesaAdiada` ou à `ParcelaDespesa` e fixa o valor real (`Cobranca`), e o **pagamento**, a saída da conta que pagou a fatura. Cobrar não paga: o `Pagamento` continua como está, pendente, ou pago, na parcela que nasceu paga. "Cobrada e não paga" é derivado, e o valor vigente é o cobrado. Uma transação cobra no máximo uma despesa ou parcela, e cada uma é cobrada por uma compra só (`ErroDespesaJaCobrada`); uma saída paga no máximo uma simples, enquanto um pagamento de fatura paga várias despesas do cartão, e só elas: a saída que paga uma não paga a outra. Valor diferente do projetado é aceito, sem tolerância e sem mudar as parcelas seguintes. O `Pago` sem transação tem o efetivo igual ao projetado, e a simples que nasceu paga sem transação aceita a saída. Desfazer é pelo tipo da transação: a saída da conta volta a simples para pendente, com os efetivos nulos, e a compra do cartão perde a cobrança que fez; a despesa do cartão que consta numa fatura com pagamento registrado (`PagamentoFatura`), mesmo que o vínculo tenha vindo depois, falha com `ErroDespesaJaPaga`, e a parcela que nasceu paga perde a cobrança e continua paga. A despesa estornada perde a cobrança e o estorno juntos e volta a pendente. A transação vinculada não pode ser apagada: as FKs impedem, conferidas só no commit para a cascata do usuário funcionar. O `ConciliacaoParcelasService` cobra as parcelas de uma vez, sempre pela regra da parcelada do `VinculoTransacaoService`, e a idempotência vem do estado: só entram transação livre e parcela sem cobrança. Desfazer o vínculo registra a transação na despesa (`VinculosDesfeitos`), no mesmo `Despesa.DesfazerVinculo`, e a conciliação automática não refaz o par: entre gêmeas, a transação procura a outra. A despesa nunca guarda como desfeito o vínculo de uma transação que ela usa: vincular de novo à mão tira o registro. O `Vincular` recusa o par desfeito (`ErroVinculoDesfeito`), a não ser que quem chama diga que o refaz a pedido do usuário, e devolve se o refez. O pagamento da fatura desfeito não registra nada, porque a cobrança continua. A reabertura da avaliação também não, porque ninguém desfez o vínculo de fato. Limitação aceita: cada transação fica com a primeira parcela livre que a aceita, então, entre gêmeas com vínculo desfeito, uma pode ficar sem parcela mesmo havendo uma combinação completa, e se vincula à mão. Cobrança e pagamento dizem o que a transação fez na despesa; "vínculo" é a relação entre as duas, seja qual for o tipo, no domínio (`Vincular`, `DesfazerVinculo`, `VinculoDesfeito`) e na fronteira (rotas, `prever_vinculo`, `confirmar_vinculo`).
- **Estorno**: a entrada da fatura que devolve uma compra inteira. A `Cobranca` guarda o id dele, então nenhuma despesa ou parcela fica **estornada** sem ter sido cobrada. Só o `ConciliacaoEstornosService` a estorna; as transações são apenas lidas, e cada despesa muda sozinha. Ele roda sobre todas as faturas importadas quando o worker trata a fatura nova ou o alias novo, quando uma compra do cartão é vinculada, à mão (pela API ou pelo servidor MCP) ou pelo vínculo automático, e quando se chama a rota de conciliação dos estornos, que alcança as faturas importadas antes.
  - O `TransacaoCartao.EhEstornoDe` reconhece o par: mesmo cartão, mesma fatura, mesmo valor, data não anterior à da compra e o texto dela, igual ou com o prefixo "Estorno" e um espaço. Só vale o par único nos dois sentidos, e a compra ainda sem despesa também conta para o empate. O estorno parcial, o que chega noutra fatura e o empatado não são registrados: ficam sem cobrança, como toda entrada do cartão sem par, e o `ListarEstornosSemCobranca` os aponta. O de compra sem despesa também espera, e é registrado quando ela tiver uma.
  - A cobrança já paga pela fatura também é estornada: ela deixa de sair paga, e as outras despesas da fatura continuam pagas. O pagamento da fatura continua registrado, mesmo quando a única despesa dela é estornada, e outra saída segue recusada.
  - A parcela sem cobrança e não paga fica **cancelada** quando uma anterior foi estornada, e pendente quando nenhuma foi. A raiz reaplica a regra ao estornar e ao desfazer o vínculo, e o resultado não depende da ordem em que as faturas chegam, a não ser pela parcela que nasceu paga, que nunca é cancelada: quais nascem pagas depende da primeira fatura que trouxe a compra. Se uma fatura cobrar a cancelada, ela volta a pendente, já cobrada, e as outras canceladas continuam assim.
  - Limitações aceitas: estornar uma cobrança paga diminui o balanço de um mês já fechado; a parcela cancelada não acompanha a troca do ciclo do cartão e, se reabrir, fica com o dia de vencimento antigo, no mesmo mês; não se desfaz só o estorno, desfaz-se o vínculo da compra; e a parcela que nasceu paga, foi cobrada e estornada volta a pendente, e não a paga, quando o vínculo é desfeito.
- **Pagamento da fatura**: o `PagamentoFaturaService.Pagar` registra que uma saída da conta, de qualquer conta do usuário, pagou uma fatura; a entrada no cartão nunca paga. A fatura (`FaturaCartao`) junta os cartões que saem nela (`Cartao.EhDaMesmaFaturaQue`: mesmo banco, dia de vencimento e dia de fechamento), como os finais do C6, e o mês de vencimento. As despesas não mudam: a do cartão (`IDespesaDoCartao`: a adiada e a parcelada) que tem cobrança e está pendente sai paga na leitura do mês, com a data da saída e o valor cobrado como efetivo, também a que for cobrada ou vinculada depois; a parcela que nasceu paga e a despesa estornada ficam como estão. A fatura precisa ter sido importada, por qualquer cartão dela (`FaturaCartao.FoiImportadaNoMes`), senão falha com `ErroFaturaNaoImportada`, que costuma ser o mês ou o cartão errado; a importada sem nenhuma despesa pode ser paga. Uma saída paga a fatura inteira: repetir com a mesma saída inclui os cartões que entraram na fatura, e outra saída falha com `ErroFaturaPagaPorOutraSaida`; a saída que já pagou outro mês ou outra fatura falha com `ErroTransacaoPagouOutraFatura`. A saída que está numa transferência própria vigente falha com `ErroTransacaoEmTransferenciaPropria`, e o aporte numa empresa do usuário, com `ErroTransacaoEhAporte`. O pagamento registrado vale até ser desfeito, mesmo que a saída passe a ser aporte. Desfazer apaga o registro, e as despesas da fatura voltam a sair pendentes, com a cobrança. Limitações aceitas: pagamento parcial e rotativo ficam fora, e valor e data da saída não bloqueiam, porque o acerto da escolha é de quem paga.
- **Pagamento gravado da fatura** (`PagamentoFatura`): o fato de que uma saída da conta quitou a fatura de um mês, com a saída, a data dela e os cartões cobertos (`CartaoFaturaPaga`), nunca vazios e todos do mesmo mês de vencimento. Quem o registra é o `PagamentoFaturaService`, que confere antes a saída e a importação da fatura. Só nasce pela `PagamentosFaturas`, a coleção de todos os do usuário, que confere que todos são dele, que nenhuma saída está em dois e que nenhum cartão se repete no mês. O `Registrar` cobre todos os cartões da `FaturaCartao`, também os sem importação. A saída que já pagou outro mês, ou uma fatura sem cartão em comum, falha com `ErroTransacaoPagouOutraFatura`, e a fatura com um cartão já pago por outra saída, com `ErroFaturaPagaPorOutraSaida`. Repetir com a mesma saída inclui os cartões que nenhum pagamento cobre, e não muda nada quando não há o que incluir. Que saída pagou um cartão vem dos cartões gravados, nunca do ciclo atual: quando um ciclo corrigido junta duas faturas pagas, cada cartão mantém a sua saída. Só o pagamento é agregado; a fatura (`FaturaCartao`) continua calculada: os cartões, o vencimento e o total dela saem do que já está gravado, e guardá-los criaria cópias a manter em dia, enquanto o pagamento não se calcula. A decisão volta à mesa se for preciso controlar pagamento parcial, rotativo ou a situação da fatura.
- **Candidatos a pagamento de fatura**: o `CandidatosPagamentoFaturaService` aponta, sem gravar nada, a saída da conta que provavelmente pagou uma fatura (`CandidatoPagamentoFatura`), e o pagamento continua explícito, pelo `PagamentoFaturaService`. A fatura do mês `M` é cada grupo do `FaturaCartao.TodasVencendoEm`, e a `FaturaCartaoAberta.Abrir` dá o total dela, pelo `FaturaCartao.CalcularTotal`, `−Σ Valor` das transações com `TransacaoCartao.CompoeTotalFatura`: de um cartão dela, trazidas pela fatura que vence em `M` (`MesVencimentoFatura`), sem o pagamento da anterior; entram as compras, as parcelas, os estornos e as tarifas, e só há candidato com total positivo. O vencimento é o real, o que a importação da fatura gravou (`ImportacaoFatura.VencimentoImportado`): a fatura sem importação no mês fica de fora, e a regra de um vencimento por fatura deixa usar o de qualquer importação dela. A fatura já paga por uma saída (`PagamentosFaturas.FaturaEstaPaga`) fica de fora, assim como a saída que já pagou alguma despesa ou fatura, a que está numa transferência própria vigente e o aporte numa empresa do usuário. A saída candidata é uma `TransacaoConta` com `EhSaida`, com o valor exatamente igual ao total e a data na janela do `VencimentoFatura.AceitaPagamentoEm` (`FaturaCartaoAberta.AceitaPagamento`): de 7 dias antes a 7 dias depois do vencimento, em dias corridos, com as pontas. Só vale o par único nos dois sentidos, uma saída só para a fatura e uma fatura só para a saída; o empate e a ausência ficam para o pagamento manual. O empate conta também as faturas dos meses vizinhos, cujas janelas cruzam as dos meses pedidos (`MesesConferidos`), e por isso o candidato é o mesmo pela importação do extrato, pela da fatura e pela consulta do mês. O candidato guarda a saída pelo id (`IdSaida`), e o `IdCartao` é o menor id da fatura, para a escolha não depender da ordem. Limitações aceitas: o pagamento em mais de uma saída, o parcial e o com centavos de diferença (IOF, tarifa) não viram candidato.
- **Transferência própria** (`TransferenciaPropria`): a saída de uma conta do usuário e a entrada em outra conta dele que são o mesmo movimento, que não é receita nem despesa. Não é vínculo, que é só de transação com despesa, e "transferência" sozinha também é a TED ou o Pix para terceiros. As duas transações são apenas lidas, e o valor é o delas. A saída e a entrada formam o `ParTransferenciaPropria`, que recusa a mesma transação nos dois lados. Uma transação está em no máximo uma transferência vigente, e quem garante é a `TransferenciasProprias`, a coleção de todas as do usuário, a única que as cria e refaz. Desfazer deixa a linha marcada como desfeita: nada refaz aquele par sozinho, nem registra outro com os mesmos dados, e cada transação fica livre para formar par com uma de dados diferentes. Só o usuário a refaz, e a mesma linha volta a ser vigente. Entre a transferência e o vínculo com uma despesa ou o pagamento de uma fatura, vale o fato gravado primeiro, até ser desfeito: a saída que já pagou uma despesa ou uma fatura não é candidata a transferência, e a que está numa transferência vigente não se vincula nem paga fatura (`ErroTransacaoEmTransferenciaPropria`) e sai das saídas sem vínculo, da fila de beneficiários e dos candidatos a pagamento de fatura. Com o valor da fatura transferido da conta A para a B e a fatura paga pela B, a saída da A é a transferência, e só a da B é candidata a pagamento. O candidato, de um lado ou do outro, não bloqueia nada. Nenhuma restrição do banco cruza os dois fatos, então o vínculo ou o pagamento gravado ao mesmo tempo que o worker registra a transferência, ou que o usuário a refaz, deixa a saída nos dois lados. Ela não é corrigida sozinha: enquanto o usuário não desfaz um deles, os dois fatos continuam valendo, e a despesa que nasce depois do pagamento da fatura também sai paga.
- **Candidatos a transferência própria**: o `CandidatosTransferenciaPropriaService` aponta, sem gravar nada, os pares que podem ser uma transferência (`CandidatoTransferenciaPropria`). O par possível, pelo `TransacaoConta.PodeSerTransferenciaPropriaPara`, tem contas diferentes, o mesmo valor, sinais opostos e até 5 dias corridos entre as datas, para cada lado, o que cobre o fim de semana emendado com feriado. Ficam de fora, e não contam para o empate, a saída que já pagou despesa ou fatura, a transação em transferência vigente e a de uma empresa do usuário, entrada ou saída.
  - **Prova:** a `Contraparte` de cada transação é conferida com o banco da conta da outra (`ObterEvidenciaContaPropria`), e o resultado é a `EvidenciaContaPropria`; a da saída e a da entrada formam a `ProvaTransferenciaPropria`. Com a mesma titularidade e o ISPB desse banco, ela é `Comprovada`; sem a titularidade, `TitularidadeNaoInformada`; com a mesma titularidade e sem o ISPB, `BancoNaoInformado`; com outra titularidade ou o ISPB de outro banco, `Contraditoria`. Uma contraditória basta para o par não existir. O par a que só falta dado continua candidato, com a evidência da saída e a da entrada: o valor igual em poucos dias é plausível entre terceiros, e gravar esse par esconderia uma despesa. O nome do usuário no texto não prova nada.
  - **Conclusivo** (`EhConclusivo`): só ele a coleção registra sozinha. A `ParesTransferenciaPropriaConclusivos` o escolhe entre os pares com a saída e a entrada comprovadas, e nenhuma transação aparece em dois. O par sem disputa é conclusivo, mesmo com datas diferentes. Os pares ligados por alguma transação em comum disputam entre si, e a proximidade das datas desempata: com tantas saídas quanto entradas, vence a combinação com a menor soma dos dias entre a saída e a entrada de cada par. É a soma, e não o par mais próximo, porque a saída de uma transferência pode cair no dia da entrada de outra. Quando outra combinação tem a mesma soma e descreve outros movimentos, todos ficam como candidatos. A combinação com um par de datas distantes demais não empata, porque não poderia ter acontecido. A que junta a saída e a entrada da mesma conta também não poderia, mas, por segurança, deixa o grupo para o usuário. Trocar entre si saídas, ou entradas, da mesma conta e da mesma data não muda nada, e elas são casadas na ordem dos ids. Por isso, na mesma data, o empate só se resolve com as saídas, ou as entradas, todas de uma conta só. Com saída ou entrada sobrando, também ficam todos como candidatos. O par que disputa uma transação com um conclusivo sai.
  - **Desfeita:** sai também o par em que a saída e a entrada têm os mesmos dados (`TransacaoConta.TemMesmosDadosQue`: conta, data, valor, titularidade e banco da contraparte) que as de uma transferência desfeita. Sem isso, desfazer as duas transferências de um empate faria a regra registrar os pares cruzados. O limite aceito: outra transferência idêntica, no mesmo dia da desfeita, também não é registrada nem aparece como candidata, até a desfeita ser refeita. O par desfeito continua na disputa, sem ser registrado: quando ele é o das datas mais próximas, os cruzados perdem para ele e ficam como candidatos. Assim, desfazer duas transferências de dias vizinhos não registra as cruzadas, e desfazer as cruzadas registra as certas. No grupo em que sobra saída ou entrada, ele sai antes da escolha.
  - **Fatos do candidato:** se o par é único nos dois sentidos (`EhParUnico`, pelo `ParesUnicos`, sem contar as transações dos conclusivos para os outros), a evidência da saída e a da entrada, e se as duas têm a mesma data (`TemMesmaData`).
  - **Quando:** o registro acontece depois de cada extrato importado, quando o worker trata o `ExtratoContaImportadoEvent`, e olha as transações de todas as contas já gravadas, porque a saída e a entrada podem chegar em importações diferentes. O registrado não é revisto: a saída cuja entrada ainda não foi importada pode ficar com a de outra transferência própria, de mesmo valor e em data próxima. O risco é aceito por ser raro e não esconder despesa, e o usuário desfaz a transferência.
- **Consultar, desfazer e refazer a transferência própria**: a consulta do mês (`GET transferencias-proprias`) separa as transferências vigentes, os candidatos que a regra não decide sozinha, cada um com os quatro fatos que dizem por quê, e as desfeitas. O mês é o da saída, e a entrada pode cair no mês vizinho. A desfeita aparece só entre as desfeitas. O par com os mesmos dados dela não aparece, e o par conclusivo que o worker ainda não registrou também não: ele aparece como transferência depois do registro, que só acontece numa importação de extrato. O par que fica conclusivo porque o usuário desfez outra transferência, ou o vínculo da saída, espera por isso a próxima importação. Desfazer (`DELETE transferencias-proprias/{idTransferenciaPropria}`) responde 404 para a transferência inexistente, a de outro usuário e a já desfeita. Refazer (`PUT` na mesma rota, pelo `TransferenciaPropriaService`) torna vigente a desfeita e não muda nada na que já é vigente; responde 404 para a inexistente e a de outro usuário, e 409 quando a saída ou a entrada já tem outro uso, dizendo qual: uma despesa, uma fatura ou outra transferência vigente. A transação de uma empresa do usuário não impede, porque o reconhecimento não é um uso, e a transferência vigente prevalece sobre ele.
- **Empresa**: uma empresa do usuário, da qual ele recebe renda e na qual faz aportes; ele pode ter várias. Tem o CNPJ, a razão social, que só serve para exibir, e ao menos um alias (`AliasEmpresa`), que tem letra ou dígito e não tem CPF nem CNPJ. O usuário tem uma empresa por raiz de CNPJ (a matriz e a filial são a mesma empresa), e cada alias é de uma empresa só, comparado sem contar a pontuação e os espaços: `A.B.C.` e `ABC` são o mesmo. Essas duas regras são da `EmpresasUsuario`, a coleção de todas as empresas do usuário, que as confere ao criar e alterar (`ErroEmpresaJaCadastrada`, `ErroAliasEmpresaJaAtribuido`). O índice único por CNPJ é a rede só para o CNPJ repetido; a raiz e o alias não têm rede no banco, e duas requisições ao mesmo tempo podem gravá-los repetidos: a coleção os aceita na leitura, para o usuário consertar o cadastro alterando uma das empresas. A empresa só nasce e só muda pela `EmpresaFactory`, que confere os aliases contra o nome do usuário: o que não diz nada além do nome dele faria das transferências próprias um aporte (`ErroAliasNaoIdentificaEmpresa`). O mesmo texto pode ser alias de uma empresa e de um beneficiário. O CNPJ e os aliases não entram em log, exceção nem `Erro`.
- **Reconhecimento da empresa**: o `ReconhecimentoEmpresaService` acha a empresa de uma `TransacaoConta` pela descrição e pela contraparte; a compra no cartão nunca é da empresa. Vale o CNPJ, comparado pela raiz, ou um alias em sequência no texto, sem contar os separadores e em limite de palavra (`ABC` não está em `ABCD`). Com mais de uma empresa no texto, vence a do CNPJ; sem ele, a do alias mais específico e, no empate, a cadastrada primeiro. Nada é gravado: o reconhecimento é calculado na leitura, e um alias novo vale na hora para todo o histórico.
- **Movimentos da empresa** (`MovimentoEmpresa`): as transações reconhecidas do mês (`GET empresas/movimentos`), cada uma com o `TipoMovimentoEmpresa`. A entrada é renda e a saída é aporte; a de valor zero fica de fora. Vale o fato gravado primeiro: a que já pagou despesa ou fatura, ou que está numa transferência própria vigente, está em uso até o usuário desfazer, mesmo que tenha sido marcada como devolução.
- **Precedência entre empresa, transferência, despesa e fatura**: o fato gravado vale primeiro, até o usuário o desfazer: a saída que já pagou despesa ou fatura e a transação de uma transferência própria vigente ficam como estão, mesmo que a empresa seja cadastrada depois. Na transação sem uso, a empresa vence: a entrada e a saída dela não formam par de transferência própria, e o aporte não se vincula a despesa nem paga fatura (`ErroTransacaoEhAporte`) e sai das saídas sem vínculo, da disputa do vínculo automático e dos candidatos a pagamento de fatura, mesmo que o texto dele seja também alias de um beneficiário. A fila de beneficiários só traz a saída para um terceiro, e por isso deixa de fora a que está numa transferência própria e o aporte, em que o texto não identifica um beneficiário; ela não olha se a saída já pagou despesa ou fatura, então a reconhecida numa empresa sai da fila mesmo assim. A despesa paga, o pagamento de fatura, a transferência própria e o aporte não formam um tipo do domínio: os três primeiros são usos, fatos gravados que valem até serem desfeitos, e o aporte é uma classificação, calculada do texto a cada leitura, que muda com o cadastro da empresa. Juntos os quatro não têm nome no negócio, e cada pergunta usa uma combinação diferente: a `PodePagarOuCobrarDespesa` deixa a despesa de fora, a `ConferirSaidaParaTerceiro`, a despesa e a fatura, e a `EstaEmUso`, do `UsoTransacaoService`, o aporte. As recusas do vínculo e do pagamento saem nesta ordem: já vinculada (no pagamento, a uma despesa ou a outra fatura), já pagou uma fatura (só no vínculo, `ErroTransacaoPagouFatura`), não é saída, em transferência própria, é aporte. No pagamento da fatura vêm depois: não é da conta, fatura não importada e fatura paga por outra saída. No vínculo automático, a trava dele responde antes de todas. A fatura já paga por uma saída que passa a ser aporte continua paga, e a despesa dela que nasce depois também sai paga.
- **Devolução de aporte** (`DevolucaoAporte`): a entrada em que a empresa devolve um aporte, e que não é renda. Nenhum texto a distingue da renda, então ela nasce como renda e é o usuário que a marca (`PUT` e `DELETE empresas/devolucoes-aporte/{idTransacao}`, os dois sem efeito quando repetidos). A marca fica na `Empresa` reconhecida na transação, e o `DevolucaoAporteService` recusa a transação que não é entrada de uma empresa do usuário (`ErroTransacaoNaoEhEntradaEmpresa`). Alterar a empresa preserva as marcas; a de uma transação que deixa de ser reconhecida nela fica sem efeito, e volta a valer se o reconhecimento voltar. Por isso, desfazer tira a marca de toda empresa que a tem, e não só da reconhecida. A marca sai com a transação.
- **Tipo da entrada** (`TipoEntrada`): o que o dinheiro que entrou numa conta representa, pelo `ClassificacaoEntradaService`. Vale o primeiro que servir, nesta ordem: a de transferência própria vigente é de conta própria; a reconhecida numa empresa é devolução de aporte, se marcada, ou renda da empresa; a de investimento é rendimento ou capital, pela `OperacaoInvestimento`; a que a fonte diz ser do próprio titular é de conta própria, mesmo sem transferência registrada ou com ela desfeita; o resto é de terceiro. Nada é gravado: é calculado na leitura. Limitações aceitas: o empréstimo, o Pix devolvido e a transferência própria ou o investimento que a fonte não identifica contam como de terceiro, e a venda de ações que a fonte classifica como provento conta como rendimento.
- **ChaveCompraParcelada**: reconhece a mesma compra parcelada entre faturas, por cartão, data, beneficiário e total de parcelas. O texto fica de fora porque o banco o muda entre faturas, e os aliases ligam cada variação ao beneficiário: quem monta a chave da compra ou da transação resolve antes o beneficiário pelo alias do texto. A `DespesaParcelada` não a guarda: o `EhDaCompra` a monta com o beneficiário que ela grava.
- **Transacao**: base abstrata da `TransacaoConta`, que veio do extrato de uma conta e guarda o `IdConta` e a `OperacaoInvestimento`, e da `TransacaoCartao`, que veio da fatura de um cartão e guarda o `IdCartao`; o tipo é a origem, e não há campo que a diga. Valor com sinal do ponto de vista do usuário (negativo é saída). A da conta só nasce pela `LoteTransacoesContaFactory`, e a do cartão, pela `LoteTransacoesCartaoFactory`: cada uma confere que a importação é da mesma conta ou do mesmo cartão, aplica as conferências comuns do `LoteTransacoesService` (a conta ou o cartão é do usuário e toda categoria do banco já é alias de uma categoria dele; o texto de beneficiário sem alias não impede o lote) e garante a `ChaveDeduplicacao` do lote. A identidade é o `IdTransacao`; a chave só reconhece o lançamento numa reimportação. Guarda a importação que a criou: a reimportação não a recria, então ela fica ligada à primeira importação que a trouxe. O `TextoBeneficiario`, calculado e sem coluna, é o texto do lançamento que diz quem recebeu o dinheiro de uma saída; a base o declara, e cada filha aplica a regra do seu lançamento (`LancamentoConta` ou `LancamentoCartao`). O alias dele, o `AliasTextoBeneficiario`, é gravado na coluna `alias_texto_beneficiario` (o texto normalizado, nulo na entrada), para as saídas de um alias e a fila de pendências serem consultadas no banco; um CHECK a liga às saídas. O beneficiário é o que tem esse texto como alias, resolvido na leitura: a transação não guarda o id dele. Só a `TransacaoCartao` tem parcela (`EhParcelada`, e o `EhParcelaPaga` na saída parcelada), a saída que gera despesa adiada (`GeraDespesaAdiada`: saída sem parcela que `MencionaBeneficiario`) e o mês da fatura. O pagamento da fatura anterior não vira transação: o dinheiro saiu da conta, onde a saída já é a transação, e ele fica na importação do principal. O `MesVencimentoFatura` é o mês da fatura que trouxe a transação, copiado da importação que a criou. A importação de uma fatura com vencimento em outro mês, que é outra fatura, não o muda: só as transações novas pegam o mês novo. Com outra data no mesmo mês, a importação é recusada (`ImportacaoFatura`). Quem recebe o id da transação de fora (o `VinculoTransacaoService`, o `PagamentoFaturaService` e o `ObterQueUsaAsync`) recebe a `Transacao` e decide pelo tipo; quem só trabalha com uma origem recebe a filha.
- **Parcela**: a parcela que o banco informou (`3/10`), com total a partir de 2 e número de 1 ao total. A compra à vista, e a `1/1`, não têm parcela. Só a fatura traz parcela, então só o `LancamentoCartao` e a `TransacaoCartao` a têm, e a `TransacaoCartao` diz se é parcelada pelo `EhParcelada`; o `CK_transacoes_parcela` repete no banco que só a linha do cartão tem parcela. Não é a `ParcelaDespesa`.
- **Importacao**: base abstrata da `ImportacaoExtrato`, de uma conta (`IdConta`), e da `ImportacaoFatura`, de um cartão (`IdCartao`). As duas só nascem pela `ImportacaoFactory`, que tira o usuário e o id da própria conta ou do próprio cartão, antes do lote de transações. Só a da fatura tem vencimento: o `Vencimento` (`VencimentoFatura`) é obrigatório nela, com o `MesVencimento` derivado. Uma fatura tem um vencimento só: o `Registrar` do cartão falha com `ErroFaturaJaImportadaComOutroVencimento`, sem registrar nada, quando um cartão da mesma fatura (`Cartao.EhDaMesmaFaturaQue`, pelo ciclo atual dos cartões) já tem uma importação com vencimento no mesmo mês e em outra data (`ImportacaoFatura.TemOutroVencimentoNoMesmoMes`, que recebe a `FaturaCartao.Importada`). A conferência (`ConferirVencimentoFatura`) compara com qualquer importação desses cartões no mês, e não só com as dos lançamentos repetidos: uma importação parcial seguida de outra sem lançamento em comum também é recusada. Não há índice único, porque a regra depende do ciclo dos cartões, que não é coluna da importação. Corrigir um vencimento importado errado depende de desfazer a importação (#54). Quantas eram novas não fica nela: são as transações ligadas a ela. O `ImportacaoExtrato.PeriodoNaoImportado` aponta o buraco entre a importação anterior da mesma conta e esta, e recusa a importação de outra conta. A `ImportacaoFatura` do principal guarda os pagamentos da fatura anterior (`PagamentosAnteriores`), e o período dela cobre também as datas deles: o principal sem compra na fatura também ganha importação quando ela traz o pagamento. Os pagamentos são o retrato do que a fonte trouxe naquela importação, sem deduplicação: reimportar a mesma fatura grava outra `ImportacaoFatura` com os mesmos pagamentos, e quem os somar soma por importação, nunca entre importações. A `ImportacaoFatura` registra, ao nascer, o `FaturaCartaoImportadaEvent` (em `Importacoes/Eventos/`, com o usuário, a importação e o cartão), que o commit grava no outbox: uma fatura com dois finais gera dois eventos. A `ImportacaoExtrato` registra do mesmo jeito o `ExtratoContaImportadoEvent`, com a conta no lugar do cartão, e o worker o trata identificando as transferências próprias.

### Erros

Cada falha prevista que é uma situação de negócio com nome próprio é um tipo derivado do `Erro` abstrato, na pasta do seu agregado, com igualdade só pelo `Codigo`; quem chama decide pelo tipo, e o endpoint mapeia cada tipo para um status. Valor que não pertence ao conceito, como a validação de um value object, falha com mensagem em texto (`Result<T>`).

| Erro | Agregado | Quando |
|---|---|---|
| `ErroCartaoJaCadastrado` | `Cartoes` | O usuário já tem um cartão do banco com o mesmo final. |
| `ErroAliasBeneficiarioJaAtribuido` | `Beneficiarios` | O alias já é de outro beneficiário do usuário; traz o id desse beneficiário. |
| `ErroCategoriasBancoNaoResolvidas` | `Categorias` | Um lançamento a importar tem uma categoria do banco que ainda não é alias de nenhuma categoria do usuário. Não traz os textos. |
| `ErroContaJaCadastrada` | `Contas` | O usuário já tem uma conta do banco com o mesmo final, de qualquer tipo. |
| `ErroContaDeOutroTipo` | `Contas` | O usuário já tem a conta, mas de outro tipo. |
| `ErroFaturaJaImportadaComOutroVencimento` | `Importacoes` | Um cartão da mesma fatura já tem importação com vencimento no mesmo mês e em outra data, pela `ImportacaoFactory.ConferirVencimentoFatura`: cada fatura tem um vencimento só. |
| `ErroVencimentoIncompativelComFatura` | `Importacoes` | O vencimento da fatura não fecha com as datas das compras dela, pela regra do `FaturaOpenFinance.ConferirVencimento`: costuma ser a fonte que agrupou na fatura compras de outra fatura. |
| `ErroOrigemNaoPertenceAoUsuario` | `Transacoes` | A conta ou o cartão do lote é de outro usuário. |
| `ErroTransacaoJaVinculada` | `Despesas` | A transação já paga ou cobra uma despesa, que pode ser a mesma do pedido; traz o id dela. |
| `ErroTransacaoPagouFatura` | `PagamentosFatura` | No vínculo e ao refazer a transferência própria: a saída já pagou uma fatura, e por isso não é despesa nem transferência; traz o id do pagamento. Desfaz-se esse pagamento antes. |
| `ErroFaturaNaoImportada` | `PagamentosFatura` | No pagamento da fatura: nenhum cartão dela tem importação que vence no mês. |
| `ErroDespesaJaPaga` | `Despesas` | A simples já foi paga por outra saída, ou, ao desfazer a cobrança, a fatura da despesa do cartão já foi paga. Desfaz-se o pagamento antes. |
| `ErroDespesaJaCobrada` | `Despesas` | A despesa do cartão ou a parcela já foi cobrada por outra compra. Para trocar, desfaz-se a cobrança antes. |
| `ErroCobrancaJaEstornada` | `Despesas` | Um estorno já devolveu a cobrança da despesa ou da parcela, e uma cobrança é devolvida uma vez só. |
| `ErroVinculoDesfeito` | `Despesas` | O usuário já desfez o vínculo da transação com a despesa, e quem vincula não disse que quer refazê-lo. |
| `ErroBeneficiarioNaoIdentificado` | `Despesas` | No vínculo automático: o texto da transação não é alias do beneficiário da despesa. |
| `ErroDespesaNaoAguardaVinculo` | `Despesas` | No vínculo automático: a despesa não aguarda vínculo no `Transacao.MesDespesa`, por ser de outro mês, estar paga ou já ter sido cobrada. |
| `ErroDespesaNaoLigadaRecorrente` | `Despesas` | Ao desfazer a ligação com a recorrente: a despesa não tem uma vigente, por ter nascido da recorrente, ser avulsa ou já ter tido a ligação desfeita. |
| `ErroCategoriaDefinidaRecorrente` | `Despesas` | Ao trocar a categoria de uma despesa: ela é de uma recorrente, nascida dela ou ligada a ela, e a categoria se troca na recorrente. |
| `ErroInicioPosteriorDespesaGravada` | `Despesas` | Ao alterar o mês de início da recorrente: ela tem despesa gravada antes do início pedido; traz o mês da primeira. |
| `ErroDespesaJaTemRecorrente` | `Despesas` | Ao confirmar a ligação de uma compra: a despesa já é de uma recorrente, nascida dela ou ligada a ela, que pode ser a mesma do pedido. |
| `ErroCompraIncompativelComRecorrente` | `Despesas` | Ao confirmar a ligação de uma compra: a despesa não é adiada, não foi cobrada, foi estornada, é de outro beneficiário ou de outra fatura, ou a recorrente não é no crédito. |
| `ErroCompraAnteriorInicioRecorrente` | `Despesas` | Ao confirmar a ligação de uma compra: o mês dela é anterior ao início da recorrente; traz o mês de início. |
| `ErroRecorrenteJaTemDespesaMes` | `Despesas` | Ao confirmar a ligação de uma compra: a recorrente já tem despesa gravada no mês, com ou sem cobrança; traz o mês. |
| `ErroVinculoAmbiguo` | `Despesas` | No vínculo automático: o `Transacao.MesDespesa` tem outra saída livre que identifica o beneficiário ou outra despesa pendente dele. |
| `ErroTransacaoEmTransferenciaPropria` | `Transferencias` | A transação está numa transferência própria vigente, e por isso não é despesa, não paga fatura nem entra em outra transferência; traz o id dela. Desfaz-se a transferência antes. |
| `ErroTransferenciaPropriaJaDesfeita` | `Transferencias` | A transferência entre contas próprias já foi desfeita. |
| `ErroEmpresaJaCadastrada` | `Empresas` | O usuário já tem uma empresa com a mesma raiz de CNPJ. |
| `ErroAliasEmpresaJaAtribuido` | `Empresas` | O alias já é de outra empresa do usuário, sem contar os separadores; traz o id dessa empresa, e não o texto. |
| `ErroAliasNaoIdentificaEmpresa` | `Empresas` | Um dos aliases da empresa só traz o nome do usuário. |
| `ErroTransacaoEhAporte` | `Empresas` | A saída é um aporte numa empresa do usuário, e por isso não é despesa nem paga fatura; traz o id e a razão social da empresa, que ficam fora da descrição. |
| `ErroTransacaoNaoEhEntradaEmpresa` | `Empresas` | Na devolução de aporte: a transação não é uma entrada da conta reconhecida numa empresa do usuário. |
| `ErroTransacaoNaoEhSaida` | `Despesas` | A transação é uma entrada ou tem valor zero. |
| `ErroOrigemIncompativelComDespesa` | `Despesas` | Simples paga com cartão; adiada cobrada pela conta ou por outro cartão; parcelada cobrada por outro cartão. |
| `ErroFaturaIncompativelComDespesa` | `Despesas` | Adiada cobrada por uma compra de um cartão da fatura dela, mas que veio na fatura de outro mês. |
| `ErroTransacaoPagouOutraFatura` | `PagamentosFatura` | No pagamento da fatura: a saída já pagou outra fatura, ou a do cartão em outro mês. Desfaz-se esse pagamento antes. |
| `ErroFaturaPagaPorOutraSaida` | `PagamentosFatura` | No pagamento da fatura: outra saída já pagou a fatura, que é paga por uma saída só. Desfaz-se esse pagamento antes. |
| `ErroParcelaIncompativelComDespesa` | `Despesas` | Transação com parcela numa despesa inteira, sem parcela numa parcelada, ou parcela de outra compra. |
| `ErroTransacaoNaoCobrouADespesa` | `Despesas` | No desfazer e no estorno: a compra do cartão não cobrou a despesa nem as parcelas dela. |
| `ErroTransacaoNaoPagouADespesa` | `Despesas` | No desfazer do vínculo: a saída da conta não pagou a despesa. |

## Importação de um extrato ou de uma fatura

O extrato, a fatura e os seus lançamentos são value objects: não têm identidade nem são gravados, mas são linguagem do negócio.

- **Extrato:** o adaptador do Open Finance produz o `Extrato`, a `ContasUsuario.ObterOuCriar` acha a conta do banco e do final dele, ou a cria, a `ImportacaoFactory` registra a `ImportacaoExtrato`, a `LoteTransacoesContaFactory` transforma os `LancamentoConta` em `TransacaoConta` ligadas a ela e a `ConferenciaSomaPeriodo`, antes da gravação, compara a soma do período com o que já estava gravado mais as novas.
  - **Conta criada na importação:** quando o usuário não tem a conta, a importação a cria com o banco, o tipo e o final que vieram do Open Finance, e ela nasce no mesmo commit do extrato, por ser agregado novo do mesmo fato; o relato diz se a criou (`ContaCriada`). A conta do mesmo final com outro tipo recusa o extrato, e nada é gravado (`ErroContaDeOutroTipo`). Esta é a primeira conferência, porque sem a conta não há importação nem lote.
  - **Janela da sincronização:** a `JanelaSincronizacao`, value object com o dia da sincronização e o período escolhido para todas as contas e cartões, quando há, dá o período de cada conta (`ObterPeriodoConta`) e o das faturas de cada cartão (`ObterPeriodoCartao`). Ela nasce uma vez por sincronização e recusa, com o `ErroPeriodoFuturo`, o período escolhido que termina depois de hoje; o começo é livre, e a fonte devolve o que guardar dele. Sem período escolhido, o padrão da conta termina sempre hoje. Na primeira sincronização da conta, são os 12 meses até hoje (`MesesPeriodoPadrao`); depois, é a releitura da última importação dela (`ImportacaoExtrato.ObterPeriodoReleitura`), de `DiasReleituraPadrao` (7) dias antes do fim dela até hoje, para pegar o que a fonte só mostrou depois, nunca começando depois de hoje. A releitura também não começa antes dos 12 meses: uma conta sem sincronizar há mais tempo que isso fica com o buraco que o `PeriodoNaoImportado` aponta. O padrão do cartão são sempre os 12 meses até hoje, sem releitura pela última importação: a fatura fechada não muda e a já importada não é regravada (`FaturasNaoImportadasService`), só tem o total conferido, então a estimativa do ciclo do cartão novo recebe todas as faturas da fonte, e a fatura recusada volta na sincronização seguinte.
- **Fatura:** o adaptador produz a `FaturaOpenFinance`, a `CartoesUsuario.ObterOuCriarCartoesFatura` devolve os cartões da fatura (`CartoesFatura`), um por final e, quando a fatura traz o pagamento da fatura anterior, o principal vigente, que o guarda (sem principal no banco, falha com `ErroCartaoPrincipalNaoDefinido`), e cada cartão ganha a sua `ImportacaoFatura` e o seu lote de `TransacaoCartao`, pela `LoteTransacoesCartaoFactory`, todos gravados juntos. A fatura não tem saldo, então não há aviso de período não importado.
  - Cada saída com parcela que ainda não tem despesa vira uma `DespesaParcelada` do cartão, pela `DespesaParceladaFactory`, gravada no mesmo commit das transações. O beneficiário e a categoria são os que têm os textos do lançamento como alias; sem categoria do banco, a despesa fica sem categoria própria. A parcela informada vence na data exata da fatura importada, e as outras, no mês delas, contado a partir do dela, no dia de vencimento do cartão.
  - A mesma compra é reconhecida pela `ChaveCompraParcelada`: cartão, data, beneficiário e total de parcelas. O valor fica de fora, e uma descrição alterada pelo banco entre faturas continua a mesma compra quando o texto novo é alias do mesmo beneficiário; o texto sem alias espera o alias. Compras gêmeas (mesma chave e mesmo número na mesma fatura, inclusive as de textos diferentes do mesmo beneficiário) viram uma despesa cada; compras distintas com a mesma chave em faturas diferentes viram uma só. No empate entre números da mesma chave, vale o menor. Quando só parte das gêmeas tem despesa, nascem tantas quantas forem as linhas a mais que as despesas existentes, e o `ComprasSemDespesaService` escolhe as linhas: cada despesa existente cobre a linha que a cobrou, depois a do valor que ela projeta, de preferência com o texto igual à descrição dela, e, sem nenhuma delas, a de menor valor. Limitações aceitas: a compra cancelada e relançada na mesma fatura gera duas despesas; se o valor da parcela mudar entre faturas e só a gêmea mais cara tiver despesa, a escolhida pode ser a errada; entre gêmeas de mesmo valor, quando o banco muda o texto entre as parcelas, a cobrança ou a despesa nova pode ficar com a gêmea errada; e a compra já cobrada por uma despesa de outro beneficiário ganha outra, porque a chave leva o beneficiário. Esta última acontece quando o alias mudou de beneficiário ou quando a parcela foi vinculada à mão antes de o texto virar alias, e aparece como duas parceladas de mesmo cartão, data e total em beneficiários diferentes: a repetida é a nova, se a parcela que a antiga tem cobrada está sem cobrança nela.
  - A importação só cria: reimportar ou importar a fatura seguinte não altera a despesa existente. O vínculo das parcelas com as transações é posterior, numa operação à parte (`ConciliacaoParcelasService`), e cada `ImportacaoFatura` deixa no outbox o `FaturaCartaoImportadaEvent`, que o worker trata depois conciliando as parcelas, em seguida os estornos (`ConciliacaoEstornosService`) e, por último, ligando as compras às recorrentes (`LigacaoRecorrenteService`), na mesma transação: a parcela só pode ser estornada depois de cobrada, e a compra estornada não pode ser ligada. A conciliação das parcelas não refaz o vínculo que foi desfeito. Não há índice único nessa chave, então duas importações ao mesmo tempo podem criar a mesma despesa duas vezes.
  - Cada compra à vista nova (`TransacaoCartao.GeraDespesaAdiada`: saída sem parcela que `MencionaBeneficiario`) sem despesa prevista vira uma `DespesaAdiada` já cobrada por ela (`CriarCobrada`) e pendente, pela `DespesaAdiadaFactory`, gravada no mesmo commit, com o beneficiário e a categoria pelos aliases, como na parcelada. O pagamento da fatura e o estorno chegam como entrada e ficam de fora. A adiada criada vence na data exata da fatura importada. A previsão (`EhPrevisaoDe`) é a adiada sem cobrança do mesmo beneficiário, no mês de vencimento da fatura importada e num cartão da mesma fatura, para a recorrente prevista num final e cobrada noutro; cada uma cobre uma compra só, e a factory recebe as novas de todos os cartões da fatura de uma vez para isso valer entre os finais. A importação não cobra a prevista: quem a cobra é o vínculo com a compra. Só as transações novas entram, então reimportar não cria de novo, e as compras à vista importadas antes desta regra não ganham despesa. Limitações aceitas: a adiada criada por engano (alias diferente da previsão) não pode ser excluída, e uma previsão já usada por uma compra numa importação volta a valer na importação seguinte enquanto não for cobrada.
- **Total da fatura:** o que o banco cobrou é comparado com a soma dos lançamentos gravados de todos os cartões da fatura, com os estornos e sem o pagamento da anterior (`ConferenciaTotalFaturaService`). A conferência vale para toda fatura lida que alguma importação trouxe, nova ou antiga. A soma vem do gravado, e não da fatura relida, porque a fonte pode deixar de devolver uma parcela antiga. A `DiferencaTotalFatura` é aviso, não impede a importação e diz quanto falta ou sobra, sem afirmar a causa. A fatura sem total na fonte não é conferida. Limitação aceita: duas contas-cartão do mesmo banco com o mesmo ciclo contam como uma fatura só, e a diferença sai errada.
- **Vencimento:** a fatura só é importada quando o vencimento fecha com as compras dela (`FaturaOpenFinance.ConferirVencimento`), e esta conferência vem antes de todas as outras.
- **Cartões da fonte:** o final sem cartão do usuário no banco da fatura ganha um, pela `CartoesUsuario.ObterOuCriarCartoesFatura`, com o papel que a conta-cartão da fonte lhe dá (o final do principal vira `Principal`, o de um adicional, `Adicional`, e o que ela não cita, `AClassificar`) e o ciclo estimado das faturas do cartão (`CicloFatura.Estimar`, o dia mais frequente do vencimento e o do fechamento), ou o `CicloFatura.Padrao` quando alguma fatura não traz o fechamento. O principal da fonte nasce mesmo sem compra na fatura. No cartão que já existe, o papel da fonte só substitui o que veio da fonte, nunca o que o usuário escolheu, e o ciclo não muda.
- **A despesa do cartão espera o alias:** o texto de beneficiário sem alias não impede a importação: a transação entra sempre, e a importação conta os textos sem alias (`BeneficiariosSemAlias`, pelo `BeneficiariosUsuario.ListarAliasesPendentes`), inclusive o da saída em transferência própria e o do aporte, que a fila de pendências deixa de fora. Na fatura, a compra sem alias fica sem despesa: as duas `CriarDaFatura` a descartam (o `BeneficiariosUsuario.ObterDoAlias` devolve vazio). Quando o alias é cadastrado, o `AliasBeneficiarioAdicionadoEvent` leva o worker a criar o que a importação teria criado se o alias já existisse: o `CriarDoAlias` cria as adiadas das compras à vista do alias ainda sem cobrança, consumindo a previsão, e o `CriarDoBeneficiario`, as parceladas, cada compra da fatura mais antiga em que aparece. As parceladas consideram as compras de todos os aliases do beneficiário, porque a `ChaveCompraParcelada` não leva o texto, e a despesa existente pode ser de qualquer um deles: assim, a compra gêmea de outro texto ganha a dela, e a compra única cujo texto muda entre faturas continua com uma só. A conciliação vincula as outras parcelas, os estornos que esperavam a despesa são registrados nas cobranças (`ConciliacaoEstornosService`), e as compras são ligadas às recorrentes (`LigacaoRecorrenteService`). A despesa nova de uma fatura já paga sai paga na leitura do mês, pelo pagamento registrado. Tratar o evento de novo não duplica, porque só entra a compra sem despesa. A compra à vista importada antes da regra das adiadas não ganha despesa. Limitação aceita: a previsão que a compra de outro alias do mesmo beneficiário consumiu na importação, sem ser cobrada, volta a valer quando o alias novo chega, como já acontece entre importações, e a compra dele pode ficar sem despesa.
- **As despesas do cartão seguem o ciclo corrigido:** cada final cujo ciclo muda de fato registra o `CicloFaturaCartaoAlteradoEvent` (em `Cartoes/Eventos/`, só com o usuário e o cartão); com o mesmo ciclo, só a origem vira `Usuario`, sem evento. O worker trata o evento pelo `ReprojecaoDespesasCartaoService`, que lê o ciclo atual do cartão: as parcelas pendentes e sem cobrança passam a vencer no dia novo, e as adiadas das recorrentes no crédito, ainda sem cobrança, ganham o vencimento e a ocorrência que a projeção do mês daria com o ciclo novo. Ficam como estão os meses em que vence uma fatura importada de qualquer final da mesma fatura, as parcelas pagas, cobradas ou canceladas e as adiadas cobradas pela fatura, e o mês de referência de nenhuma despesa muda; a ocorrência da adiada pode cair no mês anterior. Depois, na mesma transação, o worker registra os estornos e liga as compras às recorrentes (`LigacaoRecorrenteService`), porque o cartão da recorrente pode passar a sair na fatura que trouxe a compra. Tratar o evento de novo não muda nada, porque as despesas já seguem o ciclo e a compra ligada não se liga outra vez. Custo aceito: dois cartões de faturas de fato diferentes, no mesmo banco e com o mesmo ciclo, não se separam pela correção.
- **Categorias do banco resolvidas:** pela mesma regra, o extrato ou a fatura só é importado quando toda categoria do banco, de qualquer lançamento (inclusive a entrada e o estorno, que abate o gasto da categoria), já é alias de uma categoria do usuário. As duas factories do lote recebem a `CategoriasUsuario` e conferem, pelo `LoteTransacoesService`, com o `ConferirCategoriasBanco` dela, que falha com `ErroCategoriasBancoNaoResolvidas`. A despesa que o alias do beneficiário cria depois, com o lote já gravado, fica sem categoria própria quando o alias da categoria do banco foi removido nesse meio tempo: o `CategoriasUsuario.ObterDoAlias` devolve vazio, em vez de o evento falhar para sempre. Para deixar uma categoria do banco de lado, o usuário a associa à Outros. A transação não guarda o id da categoria: ela é resolvida na leitura.

- **Extrato**: o extrato de uma conta pelo Open Finance, com a conta, o período e os lançamentos, sem saldos diários, porque a fonte só informa o saldo atual. O `Criar` falha quando um lançamento tem a data fora do período, e a mensagem cita só as datas, sem repetir. A conferência que sobra é a da `ConferenciaSomaPeriodo`.
- **IdentidadeLancamento**: composta, campo a campo. Começa pela data, quando o banco não dá identificador, ou por um identificador do banco que não basta sozinho, como o número que se repete nas parcelas da mesma compra. As identidades iguais se distinguem pelo ordinal da `ChaveDeduplicacao`.
- **Lancamento**: base abstrata do lançamento que vira transação: o `LancamentoConta`, do extrato, e o `LancamentoCartao`, da fatura, cada um com o seu `Criar`. Traz a categoria do banco quando a fonte a traz, fora da identidade. O `TextoBeneficiario` diz quem recebeu o dinheiro de uma saída: o texto da contraparte no `LancamentoConta` e a descrição no `LancamentoCartao`; a entrada (inclusive o estorno) não tem. A contagem da importação o lê antes de existir transação. O `AliasTextoBeneficiario` e o `AliasCategoriaBanco` são nulos quando o texto falta ou fica vazio depois de normalizado. Só o `LancamentoCartao` tem parcela (`Parcela`, `EhAVista` e `PrimeiroMesVencimentoPossivel`) e o `GeraDespesaParcelada`, a saída com parcela que `MencionaBeneficiario`: o texto de beneficiário serve de alias, e só então a linha pode ganhar despesa. O `LancamentoCartao` e a `TransacaoCartao` são `ICompraCartao`, a linha de onde nasce a despesa do cartão, na importação ou quando o alias chega depois; o `ComoParcelada` dá, da que `GeraDespesaParcelada`, a `CompraParceladaCartao`, com a parcela sempre presente. Duas linhas com os mesmos campos são iguais como valor, e uma linha da conta nunca é igual a uma do cartão: a base declara o `ComponentesIgualdadeOrigem`, que cada filha preenche, e o usa na própria igualdade. Quem distingue duas linhas iguais é a posição no lote, na `ChaveDeduplicacao`.
- **Contraparte**: quem está do outro lado do lançamento, quem recebeu a saída ou pagou a entrada; na transferência entre contas próprias, é o próprio titular. Junta o texto da fonte, quando há, a `Titularidade` (`Mesma`, `Outra` ou `NaoInformada`) e o banco (`Ispb`), que só a de mesma titularidade tem, e nem sempre. A titularidade vem da comparação dos documentos do pagador e do recebedor (`IdentificarPelosDocumentos`), inteiros, que não são guardados: sem os dois legíveis, ela é `NaoInformada`, e nunca `Outra`, e a matriz e a filial de uma empresa são titulares diferentes. O lançamento de valor zero não tem pagador nem recebedor: quem lê a fonte não passa documento nenhum, e o domínio não confere isso. O banco é o ISPB, o código com que a fonte o informa, e não o COMPE. A do `LancamentoCartao` só tem o texto. A titularidade e o banco ficam fora da `IdentidadeLancamento` e da `ChaveDeduplicacao`: o mesmo lançamento, relido com mais ou menos dados, continua o mesmo.
- **FaturaOpenFinance**: o banco, o vencimento (`VencimentoFatura`), o fechamento (`Fechamento`) e o total cobrado (`TotalCobrado`, com sinal, negativo quando sobra crédito), que vêm da fonte, os dois últimos vazios quando ela não os informa, os lançamentos na ordem dela e os pagamentos da fatura anterior (`PagamentosAnteriores`), com pelo menos um lançamento ou um pagamento. O `ConferirVencimento` olha só as compras, as saídas: falha com `ErroVencimentoIncompativelComFatura` quando uma compra à vista é do dia do vencimento ou depois, ou quando o mês do vencimento fica antes do primeiro mês em que a compra pode vencer (`LancamentoCartao.PrimeiroMesVencimentoPossivel`: o mês da data, avançado um mês por parcela anterior) ou mais de `MaximoMesesAteVencimento` (2) meses depois dele. Separa os lançamentos por final (`Sufixos`, `LancamentosCartao`) e dá o período de cada cartão, da menor à maior data de compra (`PeriodoCartao`), e o da fatura inteira, de todos os cartões (`Periodo`). Um final fora da fatura é bug de quem chama. O pagamento da fatura anterior (`PagamentoFaturaAnterior`) não é lançamento: o adaptador o separa pelo tipo da operação que a fonte informa, com a data, o valor, a descrição e o final que a fonte deu, que pode não ser de cartão nenhum, porque o pagamento é sempre do principal vigente. O `Periodo` da fatura cobre também as datas dele, e o `PeriodoPagamentosAnteriores` dá só o delas. O `PeriodoImportacao` dá o período da importação de um cartão: o das compras dele e, quando a importação dele guarda o pagamento, também o dos pagamentos. O `ConferirPagamentoAnterior` falha quando a fatura não traz pagamento da fatura anterior, e a importação grava assim mesmo, com o texto da falha como aviso: na primeira fatura do cartão e depois de uma fatura zerada isso é esperado, e nas demais costuma ser a fonte que mudou a forma do pagamento. O `ConferirTotalCom` compara o total cobrado com o gravado, sem tolerância, e falha com a `DiferencaTotalFatura`; sem total, passa.
- **DiferencaTotalFatura**: quanto o gravado difere do total cobrado, nunca zero: a falta, quando soma menos, ou a sobra, quando soma mais. Só o `FaturaOpenFinance.ConferirTotalCom` a monta. Tem dois textos: o `Aviso`, com os valores, e o `AvisoSemValor`, só com o vencimento e o sentido, o único que pode ir ao log.
- **OperacaoInvestimento**: se o lançamento da conta é de uma operação de investimento, pelo que a fonte informou: `Rendimento` (o que o investimento rendeu e entrou na conta), `Capital` (o dinheiro investido, na aplicação e no resgate; a saída de um investimento é sempre capital) ou `NaoInformada` (a fonte não informa operação de investimento). Só o `LancamentoConta` e a `TransacaoConta` a têm. Como a titularidade, fica fora da `IdentidadeLancamento` e da `ChaveDeduplicacao`, e a reimportação não muda a da transação já gravada.
- **LancamentoFatura**: o lançamento com o final do cartão que fez a compra. O final só separa os cartões e não é gravado: a transação guarda o id do cartão.
- **ConexaoOpenFinance**: uma conexão que o usuário autorizou no Open Finance, num banco, com a situação (`SituacaoConexaoOpenFinance`: atualizada, atualizada parcialmente, quando a última atualização terminou sem alguns dados, atualizando, desatualizada ou expirada), o dia em que o consentimento vence, quando a fonte o informa, e as origens que ela dá a ler, todas do banco dela. Três conferências devolvem o aviso na mensagem do `Result`: a `ConferirAutorizacao` falha na expirada, e então as contas (`Contas`) e os cartões (`Cartoes`) dela não se leem; a `ConferirConsentimento` falha quando o consentimento vence em até 30 dias (`DiasAvisoConsentimento`) ou já venceu, e passa sem vencimento informado; a `ConferirAtualizacao` falha na atualizando, na desatualizada e na atualizada parcialmente, porque o extrato e as faturas podem vir incompletos. As mensagens da autorização e do consentimento dizem que, ao renovar a autorização, a conexão muda de identificador e precisa ser atualizada na configuração. É o que a porta do Open Finance devolve ao listar as conexões, e não é gravada.
- **OrigemOpenFinance**: base abstrata de uma conta (`ContaOpenFinance`, com o tipo e o sufixo que acham ou criam a conta) ou de um cartão (`CartaoOpenFinance`, a conta-cartão, com o final do principal vigente e os dos adicionais, quando a fonte os informa; cada lançamento da fatura traz o seu final, e o que só aparece nos lançamentos, como o de um principal substituído, não está em nenhum dos dois) de uma conexão. A `ReferenciaOpenFinance` é o id opaco que a fonte dá à origem: só serve para pedir a leitura dela na mesma sincronização, não vai ao modelo e não é gravada, porque muda quando a autorização é renovada.

```mermaid
classDiagram
    direction LR

    class Extrato {
        <<ValueObject>>
    }
    class FaturaOpenFinance {
        <<ValueObject>>
    }
    class LancamentoFatura {
        <<ValueObject>>
    }
    class DiferencaTotalFatura {
        <<ValueObject>>
    }
    class ConexaoOpenFinance {
        <<ValueObject>>
    }
    class OrigemOpenFinance {
        <<ValueObject, abstract>>
    }
    class ContaOpenFinance {
        <<ValueObject>>
    }
    class CartaoOpenFinance {
        <<ValueObject>>
    }
    class VencimentoFatura {
        <<ValueObject>>
    }
    class PagamentoFaturaAnterior {
        <<ValueObject>>
    }
    class Contraparte {
        <<ValueObject>>
    }
    class Parcela {
        <<ValueObject>>
    }
    class CartoesUsuario {
        <<FirstClassCollection>>
    }
    class Cartao {
        <<AggregateRoot>>
    }
    class Lancamento {
        <<ValueObject, abstract>>
    }
    class LancamentoConta {
        <<ValueObject>>
    }
    class LancamentoCartao {
        <<ValueObject>>
    }
    class IdentidadeLancamento {
        <<ValueObject>>
    }
    class Periodo {
        <<ValueObject>>
    }
    class ChaveDeduplicacao {
        <<ValueObject>>
    }
    class ConferenciaSomaPeriodo {
        <<service>>
    }
    class ConferenciaTotalFaturaService {
        <<service>>
    }
    class ImportacaoFactory {
        <<service>>
    }
    class LoteTransacoesContaFactory {
        <<service>>
    }
    class LoteTransacoesCartaoFactory {
        <<service>>
    }
    class DespesaParceladaFactory {
        <<service>>
    }
    class DespesaAdiadaFactory {
        <<service>>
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

    Extrato "1" *-- "*" LancamentoConta
    Extrato *-- Periodo
    Lancamento <|-- LancamentoConta
    Lancamento <|-- LancamentoCartao
    Lancamento *-- IdentidadeLancamento
    Lancamento *-- "1" Contraparte
    LancamentoCartao *-- "0..1" Parcela
    FaturaOpenFinance "1" *-- "*" LancamentoFatura
    FaturaOpenFinance *-- VencimentoFatura
    FaturaOpenFinance "1" *-- "*" PagamentoFaturaAnterior
    ImportacaoFatura "1" *-- "*" PagamentoFaturaAnterior : no principal
    LancamentoFatura *-- LancamentoCartao
    ConexaoOpenFinance "1" *-- "*" OrigemOpenFinance
    ConexaoOpenFinance *-- SituacaoConexaoOpenFinance
    OrigemOpenFinance <|-- ContaOpenFinance
    OrigemOpenFinance <|-- CartaoOpenFinance
    OrigemOpenFinance *-- ReferenciaOpenFinance
    CartoesUsuario ..> FaturaOpenFinance : os cartões da fatura
    CartoesUsuario ..> FaturaCartao : ObterFaturaCartao
    CartoesUsuario o-- Cartao : todos do usuário
    ConferenciaSomaPeriodo ..> Extrato : soma os lançamentos
    ConferenciaSomaPeriodo ..> TransacaoConta : soma as gravadas e as novas
    ConferenciaTotalFaturaService ..> FaturaOpenFinance : confere o total
    ConferenciaTotalFaturaService ..> CartoesUsuario : os cartões da fatura
    ConferenciaTotalFaturaService ..> ImportacaoFatura : só a fatura importada
    ConferenciaTotalFaturaService ..> TransacaoCartao : soma as gravadas
    FaturaOpenFinance ..> DiferencaTotalFatura : ConferirTotalCom
    DiferencaTotalFatura *-- VencimentoFatura
    ImportacaoFactory ..> ImportacaoExtrato : registra
    ImportacaoFactory ..> ImportacaoFatura : registra
    LoteTransacoesContaFactory ..> ImportacaoExtrato : liga as transações
    LoteTransacoesContaFactory ..> LancamentoConta : lê
    LoteTransacoesContaFactory ..> ChaveDeduplicacao : calcula pelo lote
    LoteTransacoesContaFactory ..> TransacaoConta : cria
    LoteTransacoesCartaoFactory ..> ImportacaoFatura : liga as transações
    LoteTransacoesCartaoFactory ..> LancamentoCartao : lê
    LoteTransacoesCartaoFactory ..> ChaveDeduplicacao : calcula pelo lote
    LoteTransacoesCartaoFactory ..> TransacaoCartao : cria
    DespesaParceladaFactory ..> LancamentoCartao : lê
    DespesaParceladaFactory ..> TransacaoCartao : lê as que esperavam o alias
    DespesaParceladaFactory ..> DespesaParcelada : cria as que faltam
    DespesaAdiadaFactory ..> TransacaoCartao : lê as novas
    DespesaAdiadaFactory ..> DespesaAdiada : cria as cobradas sem previsão
```

## Serviços de domínio

Puros, sem infraestrutura: recebem os agregados e as listas de que precisam, e quem chama os carrega pelos repositórios. Uma lista com item de outro usuário é erro de quem chama e lança `ArgumentException`.

| Serviço | O que faz |
|---|---|
| `PendenciasBeneficiarioService` | Lista a fila dos textos de beneficiário das saídas já gravadas que ainda não são alias de nenhum beneficiário do usuário (`Listar`), uma `PendenciaBeneficiario` por texto, da mais recente à mais antiga, só com a saída para um terceiro: ficam de fora a que está numa transferência própria e o aporte. A que já pagou despesa ou fatura continua na fila. |
| `BalancoMensalService` | Calcula o `BalancoMensal` de um mês (`Calcular`): o que entrou nas contas nele, pela data no extrato, dividido pelo `TipoEntrada` (`ComposicaoEntradas`), e os totais pago e pendente dos pagamentos das despesas que caem nele, lidos de cada `DespesaMes` (`Pagamento`, pelo `ValorVigente`): a despesa do cartão cobrada entra pelo valor cobrado, no pago quando o pagamento da fatura a cobre e no pendente enquanto não, e a estornada e a cancelada ficam fora dos dois. Recebe a `DespesasMes` e soma só as que contam no balanço (`ListarDoBalanco`), as transações da conta no mês, as transferências e as empresas do usuário. A transação de outro mês é recusada, como a de referência fora dos meses de referência, e a entrada na fatura do cartão fica fora: o estorno já tira a despesa dos totais. Das transações da conta nos meses de referência sai a receita a receber, pelo `PrevisaoReceitaService`. |
| `PrevisaoReceitaService` | Prevê a receita que ainda deve entrar no mês (`CalcularReceitaAReceber`): para a renda das empresas e para os rendimentos, em separado, o que falta para chegar à mediana dos meses de referência, e zero quando já chegou. Terceiros não se prevê, por ser irregular. Os meses de referência (`ListarMesesReferencia`) são os 3 anteriores ao corrente, e só contam os que têm alguma transação de conta: o mês com extrato e sem a entrada vale zero, e sem nenhum mês não há previsão. O mês que já passou não tem previsão. |
| `DespesaParceladaFactory` | Cria as despesas parceladas que as compras de uma fatura revelam e que o usuário ainda não tem (`CriarDaFatura`), reconhecendo a mesma compra pela `ChaveCompraParcelada`, com o beneficiário resolvido pelo alias do texto, e a parcela informada no vencimento da fatura importada, de onde saem também os lançamentos do cartão. Recusa a fatura de outro banco. A compra sem alias fica sem despesa. Entre compras gêmeas, a que falta é escolhida pelo `ComprasSemDespesaService`. Cria também as que esperavam um alias (`CriarDoBeneficiario`), das transações já gravadas de todos os aliases do beneficiário, percorrendo as importações do vencimento mais antigo ao mais novo, com a criada numa contando como existente nas seguintes. Só cria, nunca altera. |
| `DespesaAdiadaFactory` | Cria, das compras à vista novas de uma fatura, as despesas adiadas já cobradas e pendentes que nenhuma adiada prevista cobre (`CriarDaFatura`), no vencimento da fatura; cada previsão (`DespesaAdiada.EhPrevisaoDe`) cobre uma compra só, também de outro final da mesma fatura. Recebe só `TransacaoCartao` e recusa a de outra fatura. A compra sem alias fica sem despesa. Cria também as que esperavam um alias (`CriarDoAlias`), das compras à vista dele ainda sem cobrança, fatura a fatura, no vencimento da importação. Só cria, nunca altera: a prevista continua sem cobrança. |
| `VinculoTransacaoService` | Vincula uma saída a uma despesa (`Vincular`), conferindo se a transação já é usada (a despesa que a usa vem pela cobrança, quando ela é do cartão, ou pelo pagamento, quando é da conta), se já pagou uma fatura (`PagamentosFaturas`), se é saída, se está numa transferência própria, se é um aporte numa empresa do usuário, o tipo da transação, com um `switch` (a `TransacaoConta` ou a `TransacaoCartao`), e, na parcelada, a compra pela `ChaveCompraParcelada`, montada com o beneficiário da própria despesa: confere cartão, data, total e número. A simples é paga pela saída da conta, na data da transação; a adiada é cobrada só pela compra da fatura em que vence, de qualquer cartão dela (`FaturaCartao`, com os cartões do usuário), e a parcela, pela compra do cartão dela, sem pagar. Beneficiário, janela de data, proximidade de valor e mês da parcela não bloqueiam. Desfaz pelo tipo da transação (`DesfazerVinculo`): o cartão tira a cobrança, que a fatura paga impede (`PagamentosFaturas`), e a conta, o pagamento, e a despesa registra o vínculo como desfeito. |
| `ConferenciaSaidaService` | Diz se uma transação é uma saída que pode pagar ou cobrar despesa (`PodePagarOuCobrarDespesa`), por não ter pagado uma fatura, não estar numa transferência própria vigente nem ser um aporte numa empresa do usuário: a mesma conferência para o vínculo e as listagens que só trazem o que pode ser despesa. O pagamento de fatura e a fila de beneficiários usam a `ConferirSaidaParaTerceiro`, interna, que não olha se a saída já pagou uma fatura: o pagamento aceita de novo a saída que pagou a mesma fatura. |
| `VinculoAutomaticoService` | Vincula uma saída a uma despesa sem perguntar ao usuário (`Vincular`): confere a trava do vínculo automático, com o beneficiário da despesa e as saídas livres e as despesas pendentes do `Transacao.MesDespesa`, vincula pelo `VinculoTransacaoService`, sem refazer o par desfeito, e registra o `VinculoAutomatico` na despesa. Na falha, nada muda. |
| `PagamentoFaturaService` | Paga a fatura com uma saída da conta (`Pagar`): recebe a saída, a `FaturaCartao`, as importações de fatura do mês, a despesa que já usa a saída, os pagamentos de fatura (`PagamentosFaturas`), as transferências do usuário (`TransferenciasProprias`) e as empresas dele (`EmpresasUsuario`), registra o `PagamentoFatura` na coleção e o devolve, sem alterar despesa. Recusa a entrada, a saída do cartão, a saída que já paga uma despesa (`ErroTransacaoJaVinculada`) ou outra fatura, a que está numa transferência própria, o aporte numa empresa do usuário, a fatura não importada e a paga por outra saída. |
| `CandidatosPagamentoFaturaService` | Aponta os candidatos a pagamento de fatura dos meses pedidos (`Apontar`): recebe os meses, os cartões e, dos meses que ele confere (`MesesConferidos`, os pedidos e os vizinhos cujas faturas competem pelas mesmas saídas), as importações de fatura (`ImportacaoFatura`), as transações das faturas (`transacoesFaturas`, de `TransacaoCartao`) e as da conta que podem pagá-las (`saidasConta`, de `TransacaoConta`), as despesas que essas saídas já pagaram, os pagamentos de fatura (`PagamentosFaturas`), as transferências do usuário (`TransferenciasProprias`) e as empresas dele (`EmpresasUsuario`), e devolve os `CandidatoPagamentoFatura` únicos, pela regra dos invariantes, sem a saída em transferência própria nem o aporte. Não altera nada. |
| `CandidatosTransferenciaPropriaService` | Aponta os candidatos a transferência própria (`Apontar`): recebe as contas do usuário (`ContasUsuario`), que dão o banco de cada transação, as transações de todas elas, as despesas que as saídas já pagaram, os pagamentos de fatura (`PagamentosFaturas`), as transferências dele (`TransferenciasProprias`) e as empresas dele (`EmpresasUsuario`), e devolve os pares possíveis, com a evidência de cada transação e a marca dos conclusivos, pela regra dos invariantes. Não altera nada. |
| `EmpresaFactory` | Cria (`Criar`) e altera (`Alterar`) a empresa, conferindo os aliases contra o nome do usuário; as regras entre as empresas são da `EmpresasUsuario`. |
| `ReconhecimentoEmpresaService` | Acha a empresa do usuário numa transação da conta (`Reconhecer`) ou numa saída, a que recebeu o aporte (`ReconhecerAporte`). Não altera nada. |
| `MovimentosEmpresaService` | Lista as transações das empresas com o que cada uma representa (`Listar`): recebe as empresas, as transações da conta, as despesas que elas já pagaram, os pagamentos de fatura e as transferências do usuário. Não altera nada. |
| `ClassificacaoEntradaService` | Diz o `TipoEntrada` de uma entrada da conta (`Classificar`), pela precedência dos invariantes: recebe a transação, as transferências e as empresas do usuário. Na renda e na devolução de aporte, concorda com o `MovimentosEmpresaService`. Não altera nada. |
| `UsoTransacaoService` | Interno ao `MovimentosEmpresaService`, ao `CandidatosTransferenciaPropriaService` e ao `TransferenciaPropriaService`: diz se a transação da conta está em uso (`EstaEmUso`), por já ter pagado despesa ou fatura ou por estar numa transferência própria vigente, e qual é o uso (`ConferirSemUso`). |
| `TransferenciaPropriaService` | Refaz a transferência própria que o usuário desfez (`Refazer`), conferindo que nem a saída nem a entrada tem outro uso. A vigente fica como está. |
| `DevolucaoAporteService` | Marca a entrada como devolução de aporte, na empresa reconhecida nela (`Registrar`), e a desmarca em toda empresa que tenha a marca (`Desfazer`). |
| `EloDocumentoService` | Diz se o único elo entre a transação e o beneficiário da despesa é o documento mascarado (`IdentificaBeneficiarioApenasPeloDocumento`): a transação tem documento e, sem ele, o texto dela não traz o nome nem um alias do beneficiário. Serve à avaliação do agente, para medir o efeito da máscara. |
| `ConciliacaoParcelasService` | Cobra cada saída parcelada livre, no cartão, na parcela de mesmo número da mesma compra (`Conciliar`), pelo `VinculoTransacaoService`. Entre gêmeas, casa primeiro o valor igual ao projetado com o texto igual à descrição da despesa, depois só o valor igual e por fim a ordem de valor (`EmparelhamentoParcelasService`), com desempate pelo id. Recebe a `BeneficiariosUsuario`, para resolver o beneficiário de cada transação pelo alias do texto. Não refaz o vínculo desfeito. A transação sem parcela livre que a aceite, ou de texto ainda sem alias, volta em `SemParcela` e é tentada de novo na próxima chamada; recebe só `TransacaoCartao`, e entrada, valor zero e transação sem parcela são ignorados. Só vincula: não cria despesa nem altera transação. |
| `ConciliacaoEstornosService` | Registra cada estorno na cobrança da compra que ele devolveu (`Conciliar`), pela regra dos invariantes, e devolve a `ConciliacaoEstornos`, com os estornos que ganharam cobrança e os que continuam sem, que são tentados de novo na próxima chamada. Recebe todas as `TransacaoCartao` das faturas a conciliar, porque sem uma das compras iguais o empate não aparece, e as despesas do usuário, entre elas as que essas compras cobraram. A idempotência vem do estado: só entram transações que nenhuma cobrança estornada guarda. Lista também, sem alterar nada, os estornos de uma fatura sem cobrança (`ListarEstornosSemCobranca`), que o pagamento dela não desconta. |
| `AlteracaoCategoriaDespesaService` | Troca a categoria de uma despesa, conferindo que a despesa e a categoria são do mesmo usuário. Recusa a despesa com recorrente, com `ErroCategoriaDefinidaRecorrente`. |
| `AlteracaoCategoriaRecorrenteService` | Troca a categoria de uma recorrente (`Alterar`), conferindo que as duas são do mesmo usuário, e leva a categoria atual dela às despesas gravadas que recebe (`AplicarNasDespesas`). |
| `AlteracaoCategoriaBeneficiarioService` | Define ou troca a categoria de um beneficiário (`Alterar`), conferindo que os dois são do mesmo usuário. |
| `CategoriaVigenteService` | Diz a categoria que vale para uma despesa (`ObterDaDespesa`): a própria ou, sem ela, a do beneficiário. Recebe a `BeneficiariosUsuario`. Não altera nada. |
| `AlteracaoInicioRecorrenteService` | Altera o mês de início de uma recorrente. Recebe todas as despesas gravadas dela e recusa o início posterior a alguma, com `ErroInicioPosteriorDespesaGravada`; o início igual ao atual passa sem mudar nada. |
| `DespesaRecorrenteFactory` | Cria a despesa recorrente no crédito (`CriarNoCredito`) ou sem cartão (`CriarSemCartao`), conferindo que não repete beneficiário e descrição de uma recorrente do usuário. |
| `ImportacaoFactory` | Registra a `ImportacaoExtrato` de uma conta ou a `ImportacaoFatura` de um cartão, com o usuário e o id da própria conta ou do próprio cartão; a do cartão, com o vencimento da fatura, recusada quando a mesma fatura já foi importada com outro vencimento no mesmo mês. |
| `FaturasNaoImportadasService` | Lista as faturas lidas da fonte que nenhuma importação trouxe (`Listar`), as que a sincronização importa. A fatura já importada é a que tem uma `ImportacaoFatura` com o vencimento exato dela num cartão da mesma fatura (`ImportacaoFatura.TrouxeFatura`, sobre a `FaturaCartao.Importada`); os cartões são os já cadastrados que a importação usaria (`CartoesUsuario.ListarCadastradosFatura`), sem criar nenhum. Com outra data no mesmo mês, a fatura fica na lista, e a importação a recusa com `ErroFaturaJaImportadaComOutroVencimento`. Não altera nada. |
| `ProjecaoDespesasRecorrentesService` | Projeta as despesas de um mês sem gravar nada (`ProjetarMes`): devolve a `DespesasMes`, com as gravadas e a que cada recorrente vigente e ainda sem despesa no mês prevê, `DespesaSimples` ou `DespesaAdiada`, pelo ciclo atual do cartão. A gravada vence a projetada, e o mesmo mês projetado de novo dá a mesma despesa. Cada uma vem com o pagamento do mês, calculado pelo `PagamentoDespesaMesService` a partir da `PagamentosFaturas`. A despesa sem pagamento no mês é recusada, e a `DespesasMes` garante que há no máximo uma de cada recorrente; no banco, o índice único `(id_despesa_recorrente, mes_referencia)` é a rede. Cada despesa vem como `DespesaMesGravada` ou `DespesaMesProjetada`, com a situação (`SituacaoDespesaMes`), calculada e nunca gravada: `Prevista`, a projetada sem fatura do mês importada; `AConferir`, a da recorrente no crédito com a fatura do mês importada, por qualquer final dela, e ainda sem cobrança, gravada ou não, com a indicação de que há compra candidata; `Registrada`, as demais gravadas. No balanço contam as gravadas e as previstas: a projetada a conferir fica fora, porque a compra dela pode já contar como avulsa. Quem consulta as despesas do mês passa por essa projeção. Só com as gravadas (`IDespesaRepository.ListarGravadasDoMesAsync`) ficam a própria projeção e o gabarito da avaliação, e o `DependenciasCamadasTests` barra qualquer outro. |
| `PagamentoDespesaMesService` | Diz como está o pagamento de uma despesa num mês (`Obter`), ou o que uma transação pagou ou cobrou (`ObterDaTransacao`): quando um `PagamentoFatura` cobre o cartão dela no mês e a despesa tem cobrança e está pendente, sai pago pela saída da fatura, com a data dela e o valor cobrado; nos demais casos, é o que a despesa guarda. A prevista sem cobrança continua pendente, e a estornada, a cancelada, a nascida paga e a simples mantêm o próprio estado. É calculado na leitura, e a despesa não muda. |
| `LigacaoRecorrenteService` | Liga às recorrentes no crédito as compras que as faturas importadas trouxeram, em todos os meses com fatura importada (`LigarCompras`). Cada mês é decidido sozinho, e a recorrente fica de fora do mês em que ainda não é vigente ou já tem despesa. A compra candidata é a adiada cobrada e não estornada, sem recorrente e sem ligação desfeita, do mesmo beneficiário e da fatura do cartão da recorrente. Liga só o par sem dúvida (`ParesUnicos`): a recorrente aceita uma compra só dentro da margem dela, e nenhuma outra recorrente aceita a mesma. A recorrente que fica sem despesa ainda pode ter compra candidata (`PossuiCompraCandidata`): mais de uma compra serve, uma serve também a outra recorrente ou só há candidata fora da margem. Diz também se a fatura do mês da recorrente já foi importada (`TemFaturaImportada`). Decide para todas antes de ligar, então a ordem não muda o resultado, e ligar de novo não muda nada. Limitações aceitas: uma compra diferente do mesmo beneficiário, de valor próximo e sozinha na fatura, é ligada; e, quando o beneficiário ganha dois aliases de uma vez, cada um é tratado sozinho, e a compra do primeiro pode ser ligada antes de a do segundo ter despesa e deixar a dúvida. |
| `ConfirmacaoLigacaoRecorrenteService` | Liga a uma recorrente a compra que o usuário confirmou ser dela (`Confirmar`), a que o `LigacaoRecorrenteService` deixou em dúvida. Recebe todas as despesas gravadas da recorrente e aceita a compra fora da margem, a que serve a outra recorrente e a que teve a ligação desfeita. Recusa, sem mudar nada, a despesa que já tem recorrente, a que não é compra dela, a de mês anterior ao início e a do mês em que ela já tem despesa gravada. Lista também, mês a mês desde o início da recorrente, as compras candidatas dela, inclusive fora da margem (`ListarComprasCandidatas`): ficam de fora os meses em que ela já tem despesa gravada e a compra que teve a ligação desfeita. Limitação aceita: quando a despesa gravada da recorrente está sem cobrança, o que acontece depois de um vínculo desfeito, a compra do mês continua avulsa, e as duas contam no balanço. Vincular a compra à despesa da recorrente pede desfazer antes o vínculo dela com a avulsa, que fica pendente e ainda conta, porque não há como excluir despesa. |
| `LoteTransacoesContaFactory` | Cria as `TransacaoConta` do extrato de uma conta, ligadas à `ImportacaoExtrato` da mesma conta, com as chaves calculadas pela conta, depois das conferências do `LoteTransacoesService`. A importação de outra conta lança `ArgumentException`. |
| `LoteTransacoesCartaoFactory` | Cria as `TransacaoCartao` da fatura de um cartão, ligadas à `ImportacaoFatura` do mesmo cartão, com as chaves calculadas pelo cartão e o mês de vencimento da importação, depois das conferências do `LoteTransacoesService`. A importação de outro cartão lança `ArgumentException`. |
| `LoteTransacoesService` | Interno às duas factories do lote: confere, nesta ordem, que a conta ou o cartão é do usuário, que nenhum id de banco se repete no lote e que toda categoria do banco já é alias de uma categoria dele. |
| `ConferenciaSomaPeriodo` | Confere, antes de gravar, que as transações do período (as já gravadas e as novas) somam o mesmo que os lançamentos do extrato. A divergência é aviso. |
| `ConferenciaTotalFaturaService` | Confere se os lançamentos gravados de cada fatura lida somam o total que o banco cobrou (`Conferir`) e devolve só as diferenças (`DiferencaTotalFatura`), na ordem das faturas. Confere só a fatura que alguma importação trouxe (`ImportacaoFatura.TrouxeFatura`): a recusada, ou importada com outra data no mesmo mês, fica de fora. Não altera nada. |

## Portas

Um repositório por agregado, que enxerga só os dados do usuário atual. As consultas de cada um estão na interface.

| Porta | Agregado |
|---|---|
| `IUsuarioRepository` | `Usuario` |
| `IBeneficiarioRepository` | `Beneficiario`, pela `BeneficiariosUsuario` |
| `ICategoriaDespesaRepository` | `CategoriaDespesa`, pela `CategoriasUsuario` |
| `ICartaoRepository` | `Cartao` |
| `IContaRepository` | `ContaBancaria`, pela `ContasUsuario` |
| `ITransacaoRepository` | `Transacao` |
| `ITransacaoContaRepository` | `TransacaoConta` |
| `ITransacaoCartaoRepository` | `TransacaoCartao` |
| `IImportacaoExtratoRepository` | `ImportacaoExtrato` |
| `IImportacaoFaturaRepository` | `ImportacaoFatura` |
| `IDespesaRecorrenteRepository` | `DespesaRecorrente` |
| `IDespesaRepository` | `Despesa` |
| `ITransferenciaPropriaRepository` | `TransferenciaPropria` |
| `IPagamentoFaturaRepository` | `PagamentoFatura`, pela `PagamentosFaturas`; o único que remove |
| `IEmpresaRepository` | `Empresa`, pela `EmpresasUsuario`, na ordem do cadastro |

## Value objects

Cada value object mora na pasta do agregado dono, mesmo quando outro agregado o usa:

- `Cartoes`: `SufixoCartao`, `DiaVencimentoCartao`, `DiaFechamentoCartao`, `VencimentoFatura` (a data de vencimento de uma fatura: a exata da fatura importada ou a projetada pelo dia do cartão, com a janela de 7 dias para cada lado em que uma saída pode tê-la pago) e `FaturaCartao` (os cartões que constam na mesma fatura, o banco e o vencimento dela; a igualdade não depende da ordem dos cartões) e `FaturaCartaoAberta` (a fatura que uma importação trouxe, com o vencimento real e o total que ela cobra, um `ReaisPositivo`, à espera da saída que a paga).
- `Contas`: `SufixoConta` e o SmartEnum `TipoConta`, com os tipos de conta do Open Finance Brasil: corrente (depósito à vista), pagamento pré-paga e poupança.
- `Despesas`: `DiaOcorrenciaRecorrente`, `MesInicioRecorrente` (um `MesReferencia` de 01/1970 em diante, o primeiro que um Guid v7 representa; o `CK_despesas_recorrentes_mes_inicio` repete o limite no banco), `MargemValor` (a porcentagem de 0 a 100, com até duas casas, e os limites da margem incluídos e sem arredondar), `Pagamento` (valores projetado e efetivo, `StatusPagamento`, data projetada, sempre presente, e efetiva, o mês de referência, que é o da data projetada e não muda ao pagar nem ao reabrir, e a transação que o pagou; o `CK_despesas_pagamento_mes` e o `CK_parcelas_despesa_pagamento_mes` repetem o mês no banco; só a simples grava a transação, pelo `CK_despesas_pagamento_transacao_so_simples`, a adiada nunca é gravada como paga, pelo `CK_despesas_adiada_nunca_paga`, e a parcela não tem a coluna da transação: gravada como paga, é a que nasceu paga), `Cobranca` (a compra do cartão que cobrou a despesa adiada ou a parcela, o valor que ela fixou e o estorno que a devolveu, quando houve; os CHECKs fazem as colunas da compra e do valor andarem juntas, só na adiada e na parcela, exigem a cobrança no estorno, e ligam o status estornado ao estorno; o cancelado só cabe na parcela sem cobrança), `VinculoDesfeito` (a transação cujo vínculo com a despesa foi desfeito), `VinculoAutomatico` (a transação que o agente vinculou à despesa sem perguntar, com o `NivelConfianca`, `Media` ou `Alta`, nunca `Baixa`, os `CriteriosSugestao` e o momento), `ChaveCompraParcelada`, `ParcelaDaCompra` (a chave e o número, que agrupam a conciliação), `CandidatoPagamentoFatura` (a saída, pelo id, e a `FaturaCartaoAberta` que ela paga, que só o `CandidatosPagamentoFaturaService` monta) e os SmartEnums `FormaPagamento`, `StatusPagamento`, `SituacaoDespesaMes` (a situação da despesa no mês, calculada e nunca gravada) e `LigacaoRecorrente` (vigente ou desfeita, só na adiada ligada a uma recorrente depois de criada; os CHECKs `CK_despesas_ligacao_recorrente_so_adiada` e `CK_despesas_ligacao_recorrente` exigem a recorrente na vigente e a proíbem na desfeita).
- `PagamentosFatura`: `CartaoFaturaPaga` (o cartão, pelo id, e o mês de vencimento da fatura paga).
- `Transferencias`: `ParTransferenciaPropria` (a saída e a entrada, pelos ids, nunca a mesma transação), `ProvaTransferenciaPropria` (o que as contrapartes da saída e da entrada provam), com o SmartEnum `EvidenciaContaPropria`, e `CandidatoTransferenciaPropria` (o par, o dono e o que se sabe dele, que só o `CandidatosTransferenciaPropriaService` monta). Fica ali também a `ParesTransferenciaPropriaConclusivos`, a coleção de primeira classe dos pares que se registram sem perguntar.
- `Empresas`: `AliasEmpresa` (um texto com que a empresa aparece no extrato, com o original e o normalizado; dois são iguais sem contar os separadores), `DevolucaoAporte` (a entrada marcada, pelo id) e `MovimentoEmpresa` (a empresa e a transação, pelos ids, e o SmartEnum `TipoMovimentoEmpresa`, que só o `MovimentosEmpresaService` monta).
- `Sugestoes`: `SugestaoVinculo` (a despesa que o agente de conciliação sugere para uma transação sem vínculo, pelos ids, com o SmartEnum `NivelConfianca`, `Baixa`, `Media` e `Alta`, em ordem, os `CriteriosSugestao` que pesaram, o motivo e até 2 despesas alternativas, sem repetir entre si nem a sugerida; sugerir não vincula, e a sugestão com alternativa nunca permite o vínculo automático) e `CriteriosSugestao` (o conjunto do SmartEnum `CriterioSugestao`, `Beneficiario`, `AliasExtrato`, `Valor` e `Data`, ao menos um, sem repetição e em ordem). A pasta é própria porque ainda não há agregado dono: a sugestão não é gravada. O `NivelConfianca` e os `CriteriosSugestao` são gravados no `VinculoAutomatico` da despesa, que nasce de uma sugestão.
- `Importacoes`: o `Extrato`, a `FaturaOpenFinance`, o `LancamentoFatura`, a `DiferencaTotalFatura`, a `ConexaoOpenFinance` com as origens (`OrigemOpenFinance`, com a `ContaOpenFinance` e o `CartaoOpenFinance`, e a `ReferenciaOpenFinance`), e o SmartEnum `SituacaoConexaoOpenFinance`.
- `Transacoes`: o `Lancamento` abstrato, com o `LancamentoConta` e o `LancamentoCartao`, `Contraparte`, com o SmartEnum `Titularidade`, os SmartEnums `OperacaoInvestimento` e `TipoEntrada` (calculado na leitura, e nunca gravado), `Parcela`, `IdentidadeLancamento` e `ChaveDeduplicacao` (reconhece o mesmo lançamento numa reimportação, pela conta ou pelo cartão).

Em `Shared/ValueObjects` ficam só os conceitos sem dono: `Reais` (com sinal, e o zero sempre sem sinal), `ReaisNaoNegativo` (zero ou mais) e `ReaisPositivo` (maior que zero, que se converte em `ReaisNaoNegativo`) para dinheiro; `TextoObrigatorio`; `Periodo`, um intervalo de dias com o início e o fim inclusos, como os dias que uma importação cobre, que se amplia alguns dias para cada lado (`Ampliado`); `MesReferencia`, o calendário do balanço, nos anos de 1 a 9999 que o `DateOnly` representa, ordenado; `BalancoMensal`, o balanço de um mês, com as entradas, a receita a receber e os totais pago e pendente (`ReaisNaoNegativo`) e o `SaldoPrevisto`, a receita, recebida e a receber, menos os dois, que só o `BalancoMensalService` monta; `ComposicaoEntradas`, o que entrou nas contas num mês em seis partes (`ReaisNaoNegativo`), das quais só a renda das empresas, os rendimentos e os terceiros são `Receita`, e que também só o `BalancoMensalService` monta; `DiaValidoEmTodoMes`, a base dos dias de 1 a 28 que o `MesReferencia` aceita (o `DiaVencimentoCartao` só vai até o 24); o SmartEnum `Banco` (código COMPE, com o ISPB de cada um); `Ispb`, os 8 dígitos que identificam uma instituição no Banco Central; `TextoNormalizado`, a forma de um texto usada para comparar (aparado, espaços juntos, sem acentos, em maiúsculas), que o `Alias` e o nome da `CategoriaDespesa` usam; `Alias`, um texto da transação com o original, para exibir, e o normalizado, que decide a igualdade; `Alfanumerico`, só as letras e os dígitos ASCII de um texto; `DocumentoMascarado`, um texto do banco com os CPFs e CNPJs de verificadores válidos mascarados parcialmente (o CPF com os dígitos 4 a 8, `***.456.78*-**`, e o CNPJ com a raiz, `12.345.678/****-**`) e o CPF já mascarado pelo banco (`***.456.789-**`) normalizado para o mesmo formato, para o mesmo documento dar o mesmo texto em qualquer campo; e o `Documento` abstrato, com o `Cpf` e o `Cnpj`.

Em `Shared` fica também o `ParesUnicos`, que não é value object, porque os itens podem ser agregados: a coleção de primeira classe, genérica, dos pares sem empate entre dois lados, em que cada item aceita só o outro do seu par. A conciliação dos estornos, os candidatos a pagamento de fatura e os candidatos a transferência própria a usam.

- **Documento**: guardado sem a máscara e em maiúsculas, com os dígitos verificadores conferidos (módulo 11). O `Documento.Criar` escolhe pelo tamanho: 11 caracteres é `Cpf`, e 14 é `Cnpj`. O `Cnpj` segue a regra alfanumérica vigente desde julho de 2026, e o CNPJ só numérico é um caso particular dela. As mensagens de falha não repetem o número. O `Cnpj` identifica a `Empresa`, e os dois servem ao `DocumentoMascarado`, que só mascara os documentos de verificadores válidos. Os leitores mantêm os documentos na descrição e na contraparte, que são gravadas e exibidas assim; a máscara é aplicada ao que sair rumo ao modelo.
