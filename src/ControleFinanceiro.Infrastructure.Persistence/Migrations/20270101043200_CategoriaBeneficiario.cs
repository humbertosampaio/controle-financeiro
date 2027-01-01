using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20270101043200_CategoriaBeneficiario : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "id_categoria",
            table: "beneficiarios",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_beneficiarios_id_categoria",
            table: "beneficiarios",
            column: "id_categoria");

        migrationBuilder.AddForeignKey(
            name: "FK_beneficiarios_categorias_despesa_id_categoria",
            table: "beneficiarios",
            column: "id_categoria",
            principalTable: "categorias_despesa",
            principalColumn: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_beneficiarios_categorias_despesa_id_categoria",
            table: "beneficiarios");

        migrationBuilder.DropIndex(
            name: "IX_beneficiarios_id_categoria",
            table: "beneficiarios");

        migrationBuilder.DropColumn(
            name: "id_categoria",
            table: "beneficiarios");
    }
}
