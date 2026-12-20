using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261220031950_PagamentoFaturaAnteriorNaImportacao : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // O pagamento da fatura anterior deixa de ser transação e passa a ser dado da importação do principal. Sem migração
        // de dados, com o aceite do dono (#302): o banco local é refeito pela importação da Pluggy.
        migrationBuilder.DropCheckConstraint(
            name: "CK_transacoes_pagamento_fatura_anterior",
            table: "transacoes");

        migrationBuilder.DropColumn(
            name: "eh_pagamento_fatura_anterior",
            table: "transacoes");

        migrationBuilder.CreateTable(
            name: "pagamentos_fatura_anterior",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                data = table.Column<DateOnly>(type: "date", nullable: false),
                valor = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                descricao = table.Column<string>(type: "text", nullable: false),
                sufixo = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                id_importacao = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_pagamentos_fatura_anterior", x => x.id);
                table.CheckConstraint("CK_pagamentos_fatura_anterior_sufixo", "sufixo ~ '^[0-9]{4}$'");
                table.CheckConstraint("CK_pagamentos_fatura_anterior_valor", "valor >= 0");
                table.ForeignKey(
                    name: "FK_pagamentos_fatura_anterior_importacoes_id_importacao",
                    column: x => x.id_importacao,
                    principalTable: "importacoes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_pagamentos_fatura_anterior_id_importacao",
            table: "pagamentos_fatura_anterior",
            column: "id_importacao");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "pagamentos_fatura_anterior");

        migrationBuilder.AddColumn<bool>(
            name: "eh_pagamento_fatura_anterior",
            table: "transacoes",
            type: "boolean",
            nullable: true);

        // O CHECK exige a marca em toda linha do cartão, e os pagamentos que voltam não são recriados como transação.
        migrationBuilder.Sql("UPDATE transacoes SET eh_pagamento_fatura_anterior = false WHERE tipo = 'cartao';");

        migrationBuilder.AddCheckConstraint(
            name: "CK_transacoes_pagamento_fatura_anterior",
            table: "transacoes",
            sql: "(tipo = 'cartao') = (eh_pagamento_fatura_anterior IS NOT NULL) AND (eh_pagamento_fatura_anterior IS NOT TRUE OR (valor >= 0 AND parcela_numero IS NULL))");
    }
}
