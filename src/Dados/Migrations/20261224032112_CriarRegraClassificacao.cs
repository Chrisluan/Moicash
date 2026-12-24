using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarRegraClassificacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "regra_classificacao",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    categoria_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    centro_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    projeto_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    contato_id = table.Column<Guid>(type: "binary(16)", nullable: true),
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
                    table.PrimaryKey("PK_regra_classificacao", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_regra_classificacao_categoria_tenant_id_categoria_id",
                        columns: x => new { x.tenant_id, x.categoria_id },
                        principalTable: "categoria",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_regra_classificacao_centro_tenant_id_centro_id",
                        columns: x => new { x.tenant_id, x.centro_id },
                        principalTable: "centro",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_regra_classificacao_contato_tenant_id_contato_id",
                        columns: x => new { x.tenant_id, x.contato_id },
                        principalTable: "contato",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_regra_classificacao_projeto_tenant_id_projeto_id",
                        columns: x => new { x.tenant_id, x.projeto_id },
                        principalTable: "projeto",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_regra_classificacao_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_regra_classificacao_tenant_id_categoria_id",
                table: "regra_classificacao",
                columns: new[] { "tenant_id", "categoria_id" });

            migrationBuilder.CreateIndex(
                name: "IX_regra_classificacao_tenant_id_centro_id",
                table: "regra_classificacao",
                columns: new[] { "tenant_id", "centro_id" });

            migrationBuilder.CreateIndex(
                name: "IX_regra_classificacao_tenant_id_contato_id",
                table: "regra_classificacao",
                columns: new[] { "tenant_id", "contato_id" });

            migrationBuilder.CreateIndex(
                name: "IX_regra_classificacao_tenant_id_projeto_id",
                table: "regra_classificacao",
                columns: new[] { "tenant_id", "projeto_id" });

            migrationBuilder.CreateIndex(
                name: "IX_regra_classificacao_tenant_id_rev",
                table: "regra_classificacao",
                columns: new[] { "tenant_id", "rev" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "regra_classificacao");
        }
    }
}
