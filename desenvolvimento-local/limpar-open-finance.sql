-- Apaga o que o Open Finance traz e o que nasce dele, para sincronizar do zero: como rodar em ambiente-local.md.
-- Sai: contas, importações, transações, os vínculos e as cobranças ligados a elas, as transferências próprias entre elas,
-- inclusive as desfeitas, as marcas de devolução de aporte, as despesas adiadas e parceladas nascidas das faturas e as
-- mensagens do outbox.
-- Fica: usuários e descontos salariais, cartões, beneficiários, categorias e empresas com os aliases, despesas
-- recorrentes e as despesas geradas por elas, pendentes de novo, sem vínculo nem cobrança.
-- Ordem pelas FKs da Persistence: as despesas deixam de apontar para transacoes antes de as transações saírem;
-- transacoes sai antes de importacoes e de contas, e leva as transferencias_proprias e as
-- devolucoes_aporte pela FK em cascata;
-- pagamentos_fatura_anterior sai antes de importacoes.
-- Rodar com psql -v ON_ERROR_STOP=1: qualquer erro desfaz tudo.

BEGIN;

-- Parceladas nascem só da fatura (DespesaParceladaFactory); as parcelas saem pela FK id_despesa em cascata.
-- Adiadas sem recorrente nascem só da fatura (DespesaAdiada.CriarCobrada, com idDespesaRecorrente nulo). As que têm
-- ligacao_recorrente também: a geração do mês as ligou à recorrente depois (DespesaAdiada.LigarRecorrente).
DELETE FROM despesas
WHERE tipo = 'parcelada'
   OR (tipo = 'adiada' AND (id_despesa_recorrente IS NULL OR ligacao_recorrente IS NOT NULL));

-- Adiadas geradas pelas recorrentes: sem cobrança nem estorno e com o pagamento reaberto (Pagamento.Reabrir: pendente,
-- sem data e valor efetivos nem transação). As mudanças vão juntas por causa do CK_despesas_adiada_paga_cobrada e do
-- CK_despesas_estorno.
UPDATE despesas
SET id_transacao_cobranca = NULL,
    valor_cobrado = NULL,
    id_transacao_estorno = NULL,
    status_pagamento = 0,
    data_pagamento_efetiva = NULL,
    valor_pagamento_efetivo = NULL,
    id_transacao_pagamento = NULL
WHERE tipo = 'adiada'
  AND (id_transacao_cobranca IS NOT NULL OR id_transacao_pagamento IS NOT NULL);

-- Simples vinculadas a uma saída da conta: o pagamento reaberto. As pagas sem transação ficam como estão.
UPDATE despesas
SET status_pagamento = 0,
    data_pagamento_efetiva = NULL,
    valor_pagamento_efetivo = NULL,
    id_transacao_pagamento = NULL
WHERE tipo = 'simples'
  AND id_transacao_pagamento IS NOT NULL;

DELETE FROM pagamentos_fatura_anterior;
DELETE FROM transacoes;
DELETE FROM importacoes;
DELETE FROM contas;
DELETE FROM mensagens_outbox;

-- Conferência: nada do Open Finance ficou para trás, senão o COMMIT não chega a rodar.
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM transacoes)
       OR EXISTS (SELECT 1 FROM importacoes)
       OR EXISTS (SELECT 1 FROM contas)
       OR EXISTS (SELECT 1 FROM parcelas_despesa)
       OR EXISTS (SELECT 1 FROM despesas WHERE id_transacao_pagamento IS NOT NULL OR id_transacao_cobranca IS NOT NULL)
    THEN
        RAISE EXCEPTION 'A limpeza deixou dados do Open Finance para trás.';
    END IF;
END $$;

COMMIT;
