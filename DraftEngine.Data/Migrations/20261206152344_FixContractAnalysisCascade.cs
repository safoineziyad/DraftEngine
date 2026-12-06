using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DraftEngine.Data.Migrations
{
    /// <inheritdoc />
    public partial class FixContractAnalysisCascade : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ContractAnalyses_Contracts_ContractId",
                table: "ContractAnalyses");

            migrationBuilder.AddForeignKey(
                name: "FK_ContractAnalyses_Contracts_ContractId",
                table: "ContractAnalyses",
                column: "ContractId",
                principalTable: "Contracts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ContractAnalyses_Contracts_ContractId",
                table: "ContractAnalyses");

            migrationBuilder.AddForeignKey(
                name: "FK_ContractAnalyses_Contracts_ContractId",
                table: "ContractAnalyses",
                column: "ContractId",
                principalTable: "Contracts",
                principalColumn: "Id");
        }
    }
}
