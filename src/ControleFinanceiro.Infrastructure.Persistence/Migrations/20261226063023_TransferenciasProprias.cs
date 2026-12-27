using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261226063023_TransferenciasProprias : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "transferencias_proprias",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                id_usuario = table.Column<Guid>(type: "uuid", nullable: false),
                id_transacao_saida = table.Column<Guid>(type: "uuid", nullable: false),
                id_transacao_entrada = table.Column<Guid>(type: "uuid", nullable: false),
                desfeita = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_transferencias_proprias", x => x.id);
                table.CheckConstraint("CK_transferencias_proprias_pontas", "id_transacao_saida <> id_transacao_entrada");
                table.ForeignKey(
                    name: "FK_transferencias_proprias_transacoes_id_transacao_entrada",
                    column: x => x.id_transacao_entrada,
                    principalTable: "transacoes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_transferencias_proprias_transacoes_id_transacao_saida",
                    column: x => x.id_transacao_saida,
                    principalTable: "transacoes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_transferencias_proprias_usuarios_id_usuario",
                    column: x => x.id_usuario,
                    principalTable: "usuarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_transferencias_proprias_id_transacao_entrada",
            table: "transferencias_proprias",
            column: "id_transacao_entrada",
            unique: true,
            filter: "NOT desfeita");

        migrationBuilder.CreateIndex(
            name: "IX_transferencias_proprias_id_transacao_saida",
            table: "transferencias_proprias",
            column: "id_transacao_saida",
            unique: true,
            filter: "NOT desfeita");

        migrationBuilder.CreateIndex(
            name: "IX_transferencias_proprias_id_usuario",
            table: "transferencias_proprias",
            column: "id_usuario");

        migrationBuilder.CreateIndex(
            name: "IX_transferencias_proprias_par",
            table: "transferencias_proprias",
            columns: new[] { "id_transacao_saida", "id_transacao_entrada" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "transferencias_proprias");
    }
}
