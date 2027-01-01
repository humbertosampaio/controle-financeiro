# Registros de decisão (ADRs)

Cada ADR conta por que uma decisão de arquitetura ou de regra de negócio é como é: o que se sabia na hora, o que foi escolhido, o que foi descartado e os motivos. O resto da documentação descreve como as coisas são hoje; a ADR é a exceção, porque guarda a história.

## Quando escrever

Quando valer pelo menos uma destas:

- alguém, daqui a meses, vai perguntar "por que não fizemos do outro jeito?", e o código não responde;
- uma alternativa razoável foi descartada, e sem o motivo ela seria proposta de novo;
- a decisão desfaz ou corrige outra.

A escolha que só interessa a uma issue fica no plano dela, na tabela de decisões. O código e o modelo ficam em [modelo-de-dominio.md](../modelo-de-dominio.md), e a ADR aponta para lá em vez de repetir.

## Formato

Um arquivo por decisão, `NNNN-<slug>.md`, com o próximo número livre. O título é a decisão, e não o assunto. As seções, nesta ordem:

| Seção | O que traz |
|---|---|
| Cabeçalho | Situação, data, quem decidiu, as issues ou ADRs relacionadas e, quando houver, o documento com a regra em vigor |
| **Em resumo** | A decisão e o motivo principal, em poucas linhas, para quem não vai ler o resto |
| **Contexto** | O problema e as restrições |
| **Como chegamos aqui** | Só quando a decisão corrige outra: a primeira forma, por que ela fazia sentido e o que se percebeu depois |
| **Decisão** | O que passa a valer, com o motivo de cada parte |
| **Alternativas descartadas** | Cada uma com o motivo, inclusive a que chegou a ser a recomendada |
| **Consequências** | O que melhora, o que piora e os riscos aceitos |
| **Quando rever** | O fato que faria a decisão mudar |
| **O que levar para outras decisões** | Opcional: a lição que serve além deste caso |

## Situação

`Proposta`, `Aceita`, `Substituída por NNNN` ou `Descartada`. O texto de uma ADR aceita não é reescrito quando a decisão muda: ela ganha uma nota datada no topo ou, se a decisão for outra, uma ADR nova que a substitui.

A situação fica só no cabeçalho da ADR. No PR que implementa a decisão, atualize o cabeçalho e, numa nota datada, o que ficou diferente do decidido.

## Privacidade

O repositório é público. A ADR descreve estrutura e regra: nada de valores, nomes, documentos, números de conta nem contagens tiradas de dados reais.

## Índice

- [0001 — A transferência própria é reconhecida pelo titular e pelo banco das duas pontas](0001-transferencia-propria-pelo-titular-e-pelo-banco.md)
- [0002 — Remover um valor opcional é um DELETE, e não um PATCH com nulo](0002-remover-valor-opcional-por-delete.md)
