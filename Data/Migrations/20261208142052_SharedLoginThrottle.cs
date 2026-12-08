using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocuSearch.Data.Migrations
{
    /// <inheritdoc />
    public partial class SharedLoginThrottle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // AppSettings existía sin migración: DatabaseSetup la creaba con SQL al arrancar. Se crea solo
            // si falta, con el mismo esquema, para que las bases ya desplegadas no fallen al migrar.
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'dbo.AppSettings', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.AppSettings
                    (
                        [Key] nvarchar(200) NOT NULL CONSTRAINT PK_AppSettings PRIMARY KEY,
                        [Value] nvarchar(max) NOT NULL,
                        [UpdatedUtc] datetimeoffset NOT NULL,
                        [UpdatedBy] nvarchar(254) NOT NULL
                    );
                END;
                """);

            migrationBuilder.CreateTable(
                name: "AuthThrottles",
                columns: table => new
                {
                    Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    LastTotpStep = table.Column<long>(type: "bigint", nullable: false),
                    Failures = table.Column<int>(type: "int", nullable: false),
                    FailureWindowUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LockedUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ExpiresUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthThrottles", x => x.Email);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuthThrottles_ExpiresUtc",
                table: "AuthThrottles",
                column: "ExpiresUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // AppSettings no se borra: puede ser anterior a esta migración y guarda los interruptores de motores.
            migrationBuilder.DropTable(
                name: "AuthThrottles");
        }
    }
}
