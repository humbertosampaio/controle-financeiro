-- Apaga o que o Open Finance traz e o que nasce dele, para sincronizar do zero: como rodar em ambiente-local.md.
-- Sai: contas, importações, transações, as transferências próprias entre elas, inclusive as desfeitas, as marcas de
-- devolução de aporte, os pagamentos de fatura, todas as despesas, com os vínculos e as cobranças delas, e as
-- mensagens do outbox.
-- Fica: usuários e descontos salariais, cartões, beneficiários, categorias e empresas com os aliases e despesas
-- recorrentes, cujas despesas do mês voltam a ser só previstas.
-- Ordem pelas FKs da Persistence: despesas e pagamentos_fatura saem antes de transacoes, para a qual apontam;
-- transacoes sai antes de importacoes e de contas, e leva as transferencias_proprias e as
-- devolucoes_aporte pela FK em cascata;
-- pagamentos_fatura_anterior sai antes de importacoes.
-- Rodar com psql -v ON_ERROR_STOP=1: qualquer erro desfaz tudo.

BEGIN;

-- Todas as despesas nascem do Open Finance: da compra da fatura ou do vínculo que gravou a prevista da recorrente. As
-- parcelas e os registros dos vínculos saem pela FK id_despesa em cascata.
DELETE FROM despesas;

-- Os cartões que cada pagamento cobre saem pela FK id_pagamento_fatura em cascata.
DELETE FROM pagamentos_fatura;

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
       OR EXISTS (SELECT 1 FROM despesas)
       OR EXISTS (SELECT 1 FROM pagamentos_fatura)
    THEN
        RAISE EXCEPTION 'A limpeza deixou dados do Open Finance para trás.';
    END IF;
END $$;

COMMIT;
