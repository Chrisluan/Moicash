using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class SemearPlanos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "plano",
                columns: new[] { "id", "anexos_mb", "lancamentos_mes", "moedas_extras", "nome", "ordem", "padrao", "preco_centavos", "usuarios_extras" },
                values: new object[,]
                {
                    { new Guid("01900000-0000-7000-8000-000000000001"), 0, 100, 0, "Básico", 1, false, 0L, 0 },
                    { new Guid("01900000-0000-7000-8000-000000000002"), 50, 250, 0, "Pessoal", 2, false, 0L, 0 },
                    { new Guid("01900000-0000-7000-8000-000000000003"), 75, 500, 1, "Plus", 3, false, 0L, 1 },
                    { new Guid("01900000-0000-7000-8000-000000000004"), 100, 1000, 3, "Família", 4, false, 0L, 3 },
                    { new Guid("01900000-0000-7000-8000-000000000005"), 100, 1000, 1, "Empresarial", 5, false, 0L, 2 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "plano",
                keyColumn: "id",
                keyValue: new Guid("01900000-0000-7000-8000-000000000001"));

            migrationBuilder.DeleteData(
                table: "plano",
                keyColumn: "id",
                keyValue: new Guid("01900000-0000-7000-8000-000000000002"));

            migrationBuilder.DeleteData(
                table: "plano",
                keyColumn: "id",
                keyValue: new Guid("01900000-0000-7000-8000-000000000003"));

            migrationBuilder.DeleteData(
                table: "plano",
                keyColumn: "id",
                keyValue: new Guid("01900000-0000-7000-8000-000000000004"));

            migrationBuilder.DeleteData(
                table: "plano",
                keyColumn: "id",
                keyValue: new Guid("01900000-0000-7000-8000-000000000005"));
        }
    }
}
