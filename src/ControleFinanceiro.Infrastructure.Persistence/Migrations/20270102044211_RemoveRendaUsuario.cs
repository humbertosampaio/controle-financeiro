using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20270102044211_RemoveRendaUsuario : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "descontos_salariais");

        migrationBuilder.DropCheckConstraint(
            name: "CK_usuarios_renda_bruta",
            table: "usuarios");

        migrationBuilder.DropColumn(
            name: "renda_bruta",
            table: "usuarios");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "renda_bruta",
            table: "usuarios",
            type: "numeric(14,2)",
            precision: 14,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.CreateTable(
            name: "descontos_salariais",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                descricao = table.Column<string>(type: "text", nullable: false),
                valor = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                id_usuario = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_descontos_salariais", x => x.id);
                table.CheckConstraint("CK_descontos_salariais_descricao", "btrim(descricao) <> ''");
                table.CheckConstraint("CK_descontos_salariais_valor", "valor >= 0");
                table.ForeignKey(
                    name: "FK_descontos_salariais_usuarios_id_usuario",
                    column: x => x.id_usuario,
                    principalTable: "usuarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.AddCheckConstraint(
            name: "CK_usuarios_renda_bruta",
            table: "usuarios",
            sql: "renda_bruta >= 0");

        migrationBuilder.CreateIndex(
            name: "IX_descontos_salariais_id_usuario",
            table: "descontos_salariais",
            column: "id_usuario");
    }
}
