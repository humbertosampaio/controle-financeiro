using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261229032818_MesInicioRecorrente : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // As recorrentes que já existem começam no mês em que a migration roda, no fuso do Brasil: o do banco pode ser
        // UTC, que muda de mês antes. O valor padrão sai em seguida: quem cadastra sempre manda o início.
        migrationBuilder.AddColumn<DateOnly>(
            name: "mes_inicio",
            table: "despesas_recorrentes",
            type: "date",
            nullable: false,
            defaultValueSql: "date_trunc('month', now() AT TIME ZONE 'America/Sao_Paulo')::date");

        migrationBuilder.AlterColumn<DateOnly>(
            name: "mes_inicio",
            table: "despesas_recorrentes",
            type: "date",
            nullable: false,
            oldClrType: typeof(DateOnly),
            oldType: "date",
            oldDefaultValueSql: "date_trunc('month', now() AT TIME ZONE 'America/Sao_Paulo')::date");

        migrationBuilder.AddCheckConstraint(
            name: "CK_despesas_recorrentes_mes_inicio",
            table: "despesas_recorrentes",
            sql: "mes_inicio >= DATE '1970-01-01' AND mes_inicio = date_trunc('month', mes_inicio::timestamp)::date");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_despesas_recorrentes_mes_inicio",
            table: "despesas_recorrentes");

        migrationBuilder.DropColumn(
            name: "mes_inicio",
            table: "despesas_recorrentes");
    }
}
