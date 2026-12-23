using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarMeta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "meta",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    tipo = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    categoria_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    centro_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    projeto_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    moeda = table.Column<string>(type: "varchar(3)", maxLength: 3, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    valor_centavos = table.Column<long>(type: "bigint", nullable: false),
                    inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    fim = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_meta", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_meta_categoria_tenant_id_categoria_id",
                        columns: x => new { x.tenant_id, x.categoria_id },
                        principalTable: "categoria",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_meta_centro_tenant_id_centro_id",
                        columns: x => new { x.tenant_id, x.centro_id },
                        principalTable: "centro",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_meta_projeto_tenant_id_projeto_id",
                        columns: x => new { x.tenant_id, x.projeto_id },
                        principalTable: "projeto",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_meta_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_meta_tenant_id_categoria_id",
                table: "meta",
                columns: new[] { "tenant_id", "categoria_id" });

            migrationBuilder.CreateIndex(
                name: "IX_meta_tenant_id_centro_id",
                table: "meta",
                columns: new[] { "tenant_id", "centro_id" });

            migrationBuilder.CreateIndex(
                name: "IX_meta_tenant_id_projeto_id",
                table: "meta",
                columns: new[] { "tenant_id", "projeto_id" });

            migrationBuilder.CreateIndex(
                name: "IX_meta_tenant_id_rev",
                table: "meta",
                columns: new[] { "tenant_id", "rev" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "meta");
        }
    }
}
