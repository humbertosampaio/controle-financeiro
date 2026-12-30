using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261230162158_PagamentosFatura : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "pagamentos_fatura",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                id_usuario = table.Column<Guid>(type: "uuid", nullable: false),
                id_transacao_saida = table.Column<Guid>(type: "uuid", nullable: false),
                data = table.Column<DateOnly>(type: "date", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_pagamentos_fatura", x => x.id);
                table.ForeignKey(
                    name: "FK_pagamentos_fatura_transacoes_id_transacao_saida",
                    column: x => x.id_transacao_saida,
                    principalTable: "transacoes",
                    principalColumn: "id");
                table.ForeignKey(
                    name: "FK_pagamentos_fatura_usuarios_id_usuario",
                    column: x => x.id_usuario,
                    principalTable: "usuarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "cartoes_fatura_paga",
            columns: table => new
            {
                id_cartao = table.Column<Guid>(type: "uuid", nullable: false),
                id_pagamento_fatura = table.Column<Guid>(type: "uuid", nullable: false),
                mes_vencimento = table.Column<DateOnly>(type: "date", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_cartoes_fatura_paga", x => new { x.id_pagamento_fatura, x.id_cartao });
                table.ForeignKey(
                    name: "FK_cartoes_fatura_paga_cartoes_id_cartao",
                    column: x => x.id_cartao,
                    principalTable: "cartoes",
                    principalColumn: "id");
                table.ForeignKey(
                    name: "FK_cartoes_fatura_paga_pagamentos_fatura_id_pagamento_fatura",
                    column: x => x.id_pagamento_fatura,
                    principalTable: "pagamentos_fatura",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        // O EF não gera FK adiada. Esta espera o commit porque a exclusão em cascata do usuário só chega a esta tabela pelo
        // pagamento, depois de conferir as FKs dos cartões apagados.
        migrationBuilder.Sql("""
            ALTER TABLE cartoes_fatura_paga
                ALTER CONSTRAINT "FK_cartoes_fatura_paga_cartoes_id_cartao"
                DEFERRABLE INITIALLY DEFERRED;
            """);

        migrationBuilder.CreateIndex(
            name: "IX_cartoes_fatura_paga_id_cartao_mes_vencimento",
            table: "cartoes_fatura_paga",
            columns: new[] { "id_cartao", "mes_vencimento" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_pagamentos_fatura_id_transacao_saida",
            table: "pagamentos_fatura",
            column: "id_transacao_saida",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_pagamentos_fatura_id_usuario",
            table: "pagamentos_fatura",
            column: "id_usuario");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "cartoes_fatura_paga");

        migrationBuilder.DropTable(
            name: "pagamentos_fatura");
    }
}
