using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarPlano : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "plano",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    nome = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    preco_centavos = table.Column<long>(type: "bigint", nullable: false),
                    lancamentos_mes = table.Column<int>(type: "int", nullable: false),
                    anexos_mb = table.Column<int>(type: "int", nullable: false),
                    usuarios_extras = table.Column<int>(type: "int", nullable: false),
                    moedas_extras = table.Column<int>(type: "int", nullable: false),
                    ordem = table.Column<int>(type: "int", nullable: false),
                    padrao = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plano", x => x.id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "plano");
        }
    }
}
