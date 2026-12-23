using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarLancamentoItem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "lancamento_item",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    lancamento_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    posicao = table.Column<int>(type: "int", nullable: false),
                    tipo = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    valor_centavos = table.Column<long>(type: "bigint", nullable: false),
                    categoria_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    centro_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    projeto_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    conta_destino_id = table.Column<Guid>(type: "binary(16)", nullable: true),
                    valor_destino_centavos = table.Column<long>(type: "bigint", nullable: true),
                    conciliado_destino_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    rev = table.Column<long>(type: "bigint", nullable: false),
                    criado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    excluido_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    criado_por = table.Column<Guid>(type: "binary(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lancamento_item", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_lancamento_item_categoria_tenant_id_categoria_id",
                        columns: x => new { x.tenant_id, x.categoria_id },
                        principalTable: "categoria",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lancamento_item_centro_tenant_id_centro_id",
                        columns: x => new { x.tenant_id, x.centro_id },
                        principalTable: "centro",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lancamento_item_conta_tenant_id_conta_destino_id",
                        columns: x => new { x.tenant_id, x.conta_destino_id },
                        principalTable: "conta",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lancamento_item_lancamento_tenant_id_lancamento_id",
                        columns: x => new { x.tenant_id, x.lancamento_id },
                        principalTable: "lancamento",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lancamento_item_projeto_tenant_id_projeto_id",
                        columns: x => new { x.tenant_id, x.projeto_id },
                        principalTable: "projeto",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lancamento_item_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_item_tenant_id_categoria_id",
                table: "lancamento_item",
                columns: new[] { "tenant_id", "categoria_id" });

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_item_tenant_id_centro_id",
                table: "lancamento_item",
                columns: new[] { "tenant_id", "centro_id" });

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_item_tenant_id_conta_destino_id",
                table: "lancamento_item",
                columns: new[] { "tenant_id", "conta_destino_id" });

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_item_tenant_id_lancamento_id",
                table: "lancamento_item",
                columns: new[] { "tenant_id", "lancamento_id" });

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_item_tenant_id_projeto_id",
                table: "lancamento_item",
                columns: new[] { "tenant_id", "projeto_id" });

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_item_tenant_id_rev",
                table: "lancamento_item",
                columns: new[] { "tenant_id", "rev" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lancamento_item");
        }
    }
}
