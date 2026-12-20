using ControleFinanceiro.Domain.Cartoes;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261220001440_CicloFaturaCartaoOrigem : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_cartoes_dia_fechamento",
            table: "cartoes");

        migrationBuilder.AddColumn<int>(
            name: "origem_ciclo_fatura",
            table: "cartoes",
            type: "integer",
            nullable: false,
            // Os cartões que já existem foram cadastrados pelo usuário.
            defaultValue: OrigemCicloFatura.Usuario.Value);

        migrationBuilder.AddCheckConstraint(
            name: "CK_cartoes_dia_fechamento",
            table: "cartoes",
            sql: "dia_fechamento BETWEEN 1 AND 31");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_cartoes_dia_fechamento",
            table: "cartoes");

        migrationBuilder.DropColumn(
            name: "origem_ciclo_fatura",
            table: "cartoes");

        migrationBuilder.AddCheckConstraint(
            name: "CK_cartoes_dia_fechamento",
            table: "cartoes",
            sql: "dia_fechamento BETWEEN 1 AND 28");
    }
}
