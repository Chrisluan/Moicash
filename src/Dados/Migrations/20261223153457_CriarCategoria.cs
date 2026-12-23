using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarCategoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "categoria",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    tipo = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    pai_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    chave_ativa = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true, computedColumnSql: "IF(excluido_em IS NULL, CONCAT(tipo, ':', IFNULL(HEX(pai_id), ''), ':', nome), NULL)", stored: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    rev = table.Column<long>(type: "bigint", nullable: false),
                    criado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    excluido_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    criado_por = table.Column<Guid>(type: "binary(16)", nullable: true),
                    nome = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    arquivada = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_categoria", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_categoria_categoria_tenant_id_pai_id",
                        columns: x => new { x.tenant_id, x.pai_id },
                        principalTable: "categoria",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_categoria_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_categoria_tenant_id_chave_ativa",
                table: "categoria",
                columns: new[] { "tenant_id", "chave_ativa" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_categoria_tenant_id_pai_id",
                table: "categoria",
                columns: new[] { "tenant_id", "pai_id" });

            migrationBuilder.CreateIndex(
                name: "IX_categoria_tenant_id_rev",
                table: "categoria",
                columns: new[] { "tenant_id", "rev" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "categoria");
        }
    }
}
