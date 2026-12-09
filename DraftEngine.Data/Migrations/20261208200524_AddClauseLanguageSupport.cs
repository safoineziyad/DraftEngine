using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DraftEngine.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddClauseLanguageSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LanguageCode",
                table: "Clauses",
                type: "TEXT",
                maxLength: 10,
                nullable: false,
                defaultValue: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 1,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 2,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 3,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 4,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 5,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 6,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 7,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 8,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 9,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 10,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 11,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 12,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 13,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 14,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 15,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 16,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 17,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 18,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 19,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 20,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 21,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 22,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 23,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 24,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 25,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 26,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 27,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 28,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 29,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 30,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 31,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 32,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 33,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 34,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 35,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 36,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 37,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 38,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 39,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 40,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 41,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.UpdateData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 42,
                column: "LanguageCode",
                value: "en");

            migrationBuilder.InsertData(
                table: "Clauses",
                columns: new[] { "Id", "BodyTemplate", "Category", "ContractType", "IsArchived", "IsUserDefined", "NeedsLegalReview", "IsDefaultSelected", "IsOptional", "IsSystem", "LanguageCode", "OwnerUserId", "SortOrder", "Source", "Title" },
                values: new object[,]
                {
                    { 43, "يوافق الطرفان على الحفاظ على سرية جميع المعلومات غير العامة التي يتم الإفصاح عنها من قبل أي من الطرفين بموجب هذه الاتفاقية وعدم الإفصاح عنها لأطراف ثالثة باستثناء ما هو مسموح به بموجب هذه الاتفاقية.", "Confidentiality", "MutualNda", false, false, false, true, false, true, "ar", null, 1, "System", "السرية" },
                    { 44, "تعني المعلومات السرية أي معلومات غير عامة يفصح عنها {{Party1}} أو {{Party2}} وتكون موسومة بأنها سرية أو يُعدّها الشخص المعقول سرية بطبيعتها.", "Definitions", "MutualNda", false, false, false, true, false, true, "ar", null, 2, "System", "تعريف المعلومات السرية" },
                    { 45, "لا تشمل المعلومات السرية المعلومات المتاحة للجمهور، أو المعروفة مسبقاً، أو المطوّرة بشكل مستقل، أو المستلمة بصورة مشروعة من أطراف ثالثة.", "Exclusions", "MutualNda", false, false, false, true, false, true, "ar", null, 3, "System", "الاستثناءات" },
                    { 46, "تظل هذه الاتفاقية سارية المفعول لمدة {{TermMonths}} شهراً اعتباراً من تاريخ النفاذ ({{EffectiveDate}}).", "Term", "MutualNda", false, false, false, true, false, true, "ar", null, 4, "System", "المدة" }
                });

            migrationBuilder.InsertData(
                table: "Clauses",
                columns: new[] { "Id", "BodyTemplate", "Category", "ContractType", "IsArchived", "IsUserDefined", "NeedsLegalReview", "IsDefaultSelected", "IsOptional", "IsSystem", "LanguageCode", "OwnerUserId", "SortOrder", "Source", "Title" },
                values: new object[] { 47, "تخضع هذه الاتفاقية وتُفسّر وفقاً لقوانين الاختصاص القضائي التالي: {{GoverningLaw}}.", "Governing Law", "MutualNda", false, false, true, true, false, true, "ar", null, 5, "System", "القانون الحاكم" });

            migrationBuilder.InsertData(
                table: "Clauses",
                columns: new[] { "Id", "BodyTemplate", "Category", "ContractType", "IsArchived", "IsUserDefined", "NeedsLegalReview", "IsDefaultSelected", "IsOptional", "IsSystem", "LanguageCode", "OwnerUserId", "SortOrder", "Source", "Title" },
                values: new object[,]
                {
                    { 48, "تشكل هذه الاتفاقية مجمل الاتفاق بين الطرفين فيما يتعلق بموضوعها وتلغي ما عداها من تفاهمات سابقة.", "Miscellaneous", "MutualNda", false, false, false, true, false, true, "ar", null, 6, "System", "الاتفاقية الكاملة" },
                    { 49, "لا يمنح أي نص في هذه الاتفاقية أي ترخيص أو حقوق في الملكية الفكرية للطرف الآخر.", "Intellectual Property", "MutualNda", false, false, false, true, false, true, "ar", null, 7, "System", "عدم منح ترخيص" },
                    { 50, "عند إنهاء هذه الاتفاقية، يلتزم كل طرف بإعادة أو إتلاف جميع المعلومات السرية المستلمة من الطرف الآخر.", "Return of Materials", "MutualNda", false, false, false, true, false, true, "ar", null, 8, "System", "إعادة المواد" },
                    { 51, "يقر كل طرف بأن الإخلال بهذه الاتفاقية قد يُلحق ضرراً لا يمكن جبره، وأن التعويضات المالية وحدها قد لا تكون كافية.", "Remedies", "MutualNda", false, false, false, true, false, true, "ar", null, 9, "System", "سبل الانتصاف" },
                    { 52, "لا يجوز لأي من الطرفين التنازل عن هذه الاتفاقية أو أي من حقوقه أو التزاماته بموجبها دون موافقة خطية مسبقة من الطرف الآخر.", "Assignment", "MutualNda", false, false, false, true, true, true, "ar", null, 10, "System", "التنازل" },
                    { 53, "إذا تبيّن بطلان أي حكم من أحكام هذه الاتفاقية أو عدم قابليته للتنفيذ، تبقى سائر الأحكام سارية المفعول بكامل أثرها.", "Miscellaneous", "MutualNda", false, false, false, true, true, true, "ar", null, 11, "System", "قابلية الفصل" },
                    { 54, "يجوز توقيع هذه الاتفاقية في عدة نسخ متطابقة، وتُعد كل نسخة منها أصلاً قائماً بذاته.", "Miscellaneous", "MutualNda", false, false, false, true, true, true, "ar", null, 12, "System", "النسخ المتعددة" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Clauses_LanguageCode",
                table: "Clauses",
                column: "LanguageCode");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Clauses_LanguageCode",
                table: "Clauses");

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 43);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 44);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 45);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 46);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 47);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 48);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 49);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 50);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 51);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 52);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 53);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 54);

            migrationBuilder.DropColumn(
                name: "LanguageCode",
                table: "Clauses");
        }
    }
}
