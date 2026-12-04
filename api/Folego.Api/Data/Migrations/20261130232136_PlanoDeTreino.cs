using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Folego.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class PlanoDeTreino : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlanosTreino",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Descricao = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    DiasPorSemana = table.Column<int>(type: "int", nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanosTreino", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlanosTreino_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FichasTreino",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlanoTreinoId = table.Column<int>(type: "int", nullable: false),
                    Ordem = table.Column<int>(type: "int", nullable: false),
                    Letra = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FichasTreino", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FichasTreino_PlanosTreino_PlanoTreinoId",
                        column: x => x.PlanoTreinoId,
                        principalTable: "PlanosTreino",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ItensFicha",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FichaTreinoId = table.Column<int>(type: "int", nullable: false),
                    Ordem = table.Column<int>(type: "int", nullable: false),
                    ExercicioSlug = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Series = table.Column<int>(type: "int", nullable: false),
                    RepsMin = table.Column<int>(type: "int", nullable: false),
                    RepsMax = table.Column<int>(type: "int", nullable: false),
                    DescansoSeg = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ItensFicha", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ItensFicha_FichasTreino_FichaTreinoId",
                        column: x => x.FichaTreinoId,
                        principalTable: "FichasTreino",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SessoesTreino",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    FichaTreinoId = table.Column<int>(type: "int", nullable: true),
                    LetraFicha = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    NomeFicha = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IniciadaEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    FinalizadaEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessoesTreino", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SessoesTreino_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SessoesTreino_FichasTreino_FichaTreinoId",
                        column: x => x.FichaTreinoId,
                        principalTable: "FichasTreino",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SeriesRegistradas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SessaoTreinoId = table.Column<int>(type: "int", nullable: false),
                    ExercicioSlug = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Ordem = table.Column<int>(type: "int", nullable: false),
                    CargaKg = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    Repeticoes = table.Column<int>(type: "int", nullable: false),
                    RegistradaEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SeriesRegistradas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SeriesRegistradas_SessoesTreino_SessaoTreinoId",
                        column: x => x.SessaoTreinoId,
                        principalTable: "SessoesTreino",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FichasTreino_PlanoTreinoId",
                table: "FichasTreino",
                column: "PlanoTreinoId");

            migrationBuilder.CreateIndex(
                name: "IX_ItensFicha_FichaTreinoId",
                table: "ItensFicha",
                column: "FichaTreinoId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanosTreino_UsuarioId",
                table: "PlanosTreino",
                column: "UsuarioId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SeriesRegistradas_SessaoTreinoId_ExercicioSlug",
                table: "SeriesRegistradas",
                columns: new[] { "SessaoTreinoId", "ExercicioSlug" });

            migrationBuilder.CreateIndex(
                name: "IX_SessoesTreino_FichaTreinoId",
                table: "SessoesTreino",
                column: "FichaTreinoId");

            migrationBuilder.CreateIndex(
                name: "IX_SessoesTreino_UsuarioId_IniciadaEm",
                table: "SessoesTreino",
                columns: new[] { "UsuarioId", "IniciadaEm" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ItensFicha");

            migrationBuilder.DropTable(
                name: "SeriesRegistradas");

            migrationBuilder.DropTable(
                name: "SessoesTreino");

            migrationBuilder.DropTable(
                name: "FichasTreino");

            migrationBuilder.DropTable(
                name: "PlanosTreino");
        }
    }
}
