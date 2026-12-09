using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DraftEngine.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddArabicClausesForAllContractTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Clauses",
                columns: new[] { "Id", "IsArchived", "BodyTemplate", "Category", "ContractType", "IsDefaultSelected", "IsOptional", "IsSystem", "LanguageCode", "OwnerUserId", "SortOrder", "Source", "Title" },
                values: new object[,]
                {
                    { 55, false, "يوافق الطرف المتلقي على الحفاظ على سرية جميع {{ConfidentialInformation}} وعدم الإفصاح عنها لأطراف ثالثة باستثناء ما هو مسموح به بموجب هذه الاتفاقية.", "Confidentiality", "OneWayNda", true, false, true, "ar", null, 1, "System", "السرية" },
                    { 56, false, "تعني المعلومات السرية أي معلومات غير عامة يفصح عنها الطرف المفصح وتكون موسومة بأنها سرية أو يُعدّها الشخص المعقول سرية بطبيعتها.", "Definitions", "OneWayNda", true, false, true, "ar", null, 2, "System", "تعريف المعلومات السرية" },
                    { 57, false, "لا تشمل المعلومات السرية المعلومات العامة أو المعروفة مسبقاً أو المطورة بشكل مستقل أو المستلمة بشكل مشروع من أطراف ثالثة.", "Exclusions", "OneWayNda", true, false, true, "ar", null, 3, "System", "الاستثناءات" },
                    { 58, false, "يستخدم الطرف المتلقي {{ConfidentialInformation}} فقط لغرض تقييم العلاقة بين {{Party1}} و{{Party2}} ويتخذ احتياطات معقولة لحمايتها.", "Obligations", "OneWayNda", true, false, true, "ar", null, 4, "System", "التزامات الطرف المتلقي" },
                    { 59, false, "تسري هذه الاتفاقية لمدة {{TermMonths}} شهراً من تاريخ النفاذ ({{EffectiveDate}}). وتستمر التزامات السرية بعد انتهائها.", "Term", "OneWayNda", true, false, true, "ar", null, 5, "System", "المدة" },
                    { 60, false, "عند الطلب أو عند الانتهاء، يعيد الطرف المتلقي جميع المعلومات السرية المستلمة من الطرف المفصح أو يتلفها.", "Return of Materials", "OneWayNda", true, false, true, "ar", null, 6, "System", "إعادة المعلومات أو إتلافها" }
                });

            migrationBuilder.InsertData(
                table: "Clauses",
                columns: new[] { "Id", "IsArchived", "BodyTemplate", "Category", "ContractType", "IsDefaultSelected", "IsOptional", "IsSystem", "LanguageCode", "NeedsLegalReview", "OwnerUserId", "SortOrder", "Source", "Title" },
                values: new object[] { 61, false, "تخضع هذه الاتفاقية لقوانين الاختصاص القضائي التالي: {{GoverningLaw}}.", "Governing Law", "OneWayNda", true, false, true, "ar", true, null, 7, "System", "القانون الواجب التطبيق" });

            migrationBuilder.InsertData(
                table: "Clauses",
                columns: new[] { "Id", "IsArchived", "BodyTemplate", "Category", "ContractType", "IsDefaultSelected", "IsOptional", "IsSystem", "LanguageCode", "OwnerUserId", "SortOrder", "Source", "Title" },
                values: new object[,]
                {
                    { 62, false, "يقر الطرف المفصح بأن الإخلال قد يسبب ضرراً لا يمكن إصلاحه وأن التعويضات المالية قد لا تكون كافية.", "Remedies", "OneWayNda", true, false, true, "ar", null, 8, "System", "سبل الانتصاف" },
                    { 63, false, "تشكل هذه الاتفاقية الاتفاق الكامل بين الطرفين فيما يتعلق بموضوعها.", "Miscellaneous", "OneWayNda", true, false, true, "ar", null, 9, "System", "الاتفاقية الكاملة" },
                    { 64, false, "إذا تبين أن أي بند غير صالح، يظل باقي الاتفاقية ساري المفعول بالكامل.", "Miscellaneous", "OneWayNda", true, true, true, "ar", null, 10, "System", "قابلية الفصل" },
                    { 65, false, "يوكل {{ClientName}} إلى {{ContractorName}} بصفته متعاقداً مستقلاً لأداء الخدمات الموصوفة في نطاق {{Purpose}}.", "Engagement", "IndependentContractorAgreement", true, false, true, "ar", null, 1, "System", "التعاقد / نطاق العمل" },
                    { 66, false, "{{ContractorName}} متعاقد مستقل وليس موظفاً لدى {{ClientName}}. ويتحمل {{ContractorName}} مسؤولية الضرائب والتأمين والمزايا.", "Status", "IndependentContractorAgreement", true, false, true, "ar", null, 2, "System", "صفة المتعاقد المستقل" },
                    { 67, false, "يدفع {{ClientName}} إلى {{ContractorName}} مقابل الخدمات المقدمة حسب الاتفاق. وتكون شروط الدفع كما هو محدد في تفاصيل التعاقد.", "Compensation", "IndependentContractorAgreement", true, false, true, "ar", null, 3, "System", "الأتعاب والدفع" },
                    { 68, false, "تبدأ هذه الاتفاقية في {{EffectiveDate}} وتستمر لمدة {{TermMonths}} شهراً ما لم يتم إنهاؤها مبكراً من قبل أي من الطرفين بإشعار كتابي.", "Term", "IndependentContractorAgreement", true, false, true, "ar", null, 4, "System", "المدة والإنهاء" },
                    { 69, false, "يُتنازل عن جميع الأعمال التي ينشئها {{ContractorName}} بموجب هذه الاتفاقية إلى {{ClientName}} ما لم يتم الاتفاق على خلاف ذلك كتابياً.", "Intellectual Property", "IndependentContractorAgreement", true, false, true, "ar", null, 5, "System", "حقوق الملكية الفكرية" },
                    { 70, false, "يوافق {{ContractorName}} على الحفاظ على سرية جميع {{ConfidentialInformation}} الخاصة بـ {{ClientName}} وعدم الإفصاح عنها لأطراف ثالثة.", "Confidentiality", "IndependentContractorAgreement", true, false, true, "ar", null, 6, "System", "السرية" },
                    { 71, false, "لا يتحمل أي من الطرفين مسؤولية الأضرار غير المباشرة أو العرضية أو التبعية الناشئة عن هذه الاتفاقية.", "Liability", "IndependentContractorAgreement", true, false, true, "ar", null, 7, "System", "تحديد المسؤولية" },
                    { 72, false, "يوافق {{ContractorName}} على تعويض {{ClientName}} وحمايتها من المطالبات الناشئة عن إهمال {{ContractorName}} أو سوء سلوكه المتعمد.", "Indemnification", "IndependentContractorAgreement", true, false, true, "ar", null, 8, "System", "التعويض" }
                });

            migrationBuilder.InsertData(
                table: "Clauses",
                columns: new[] { "Id", "IsArchived", "BodyTemplate", "Category", "ContractType", "IsDefaultSelected", "IsOptional", "IsSystem", "LanguageCode", "NeedsLegalReview", "OwnerUserId", "SortOrder", "Source", "Title" },
                values: new object[] { 73, false, "تخضع هذه الاتفاقية لقوانين الاختصاص القضائي التالي: {{GoverningLaw}}.", "Governing Law", "IndependentContractorAgreement", true, false, true, "ar", true, null, 9, "System", "القانون الواجب التطبيق" });

            migrationBuilder.InsertData(
                table: "Clauses",
                columns: new[] { "Id", "IsArchived", "BodyTemplate", "Category", "ContractType", "IsDefaultSelected", "IsOptional", "IsSystem", "LanguageCode", "OwnerUserId", "SortOrder", "Source", "Title" },
                values: new object[,]
                {
                    { 74, false, "تشكل هذه الاتفاقية الاتفاق الكامل بين الطرفين. وإذا تبين أن أي بند غير صالح، يظل باقي الاتفاقية ساري المفعول بالكامل.", "Miscellaneous", "IndependentContractorAgreement", true, false, true, "ar", null, 10, "System", "الاتفاقية الكاملة / قابلية الفصل" },
                    { 75, false, "يوافق {{ConsultantName}} على تقديم خدمات استشارية إلى {{ClientName}} فيما يتعلق بـ {{Purpose}} كما هو موصوف في هذه الاتفاقية.", "Services", "ConsultingAgreement", true, false, true, "ar", null, 1, "System", "الخدمات" },
                    { 76, false, "يدفع {{ClientName}} إلى {{ConsultantName}} أتعاب الاستشارة حسب الاتفاق. ويمكن استرداد المصاريف المعقولة بموافقة مسبقة.", "Compensation", "ConsultingAgreement", true, false, true, "ar", null, 2, "System", "الأتعاب والمصاريف" },
                    { 77, false, "تبدأ هذه الاتفاقية في {{EffectiveDate}} وتستمر لمدة {{TermMonths}} شهراً ما لم يتم إنهاؤها مبكراً من قبل أي من الطرفين بإشعار كتابي.", "Term", "ConsultingAgreement", true, false, true, "ar", null, 3, "System", "المدة والإنهاء" },
                    { 78, false, "{{ConsultantName}} متعاقد مستقل وليس موظفاً لدى {{ClientName}}. وليس لـ {{ConsultantName}} صلاحية لإلزام {{ClientName}}.", "Status", "ConsultingAgreement", true, false, true, "ar", null, 4, "System", "علاقة المتعاقد المستقل" },
                    { 79, false, "يوافق {{ConsultantName}} على الحفاظ على سرية جميع {{ConfidentialInformation}} الخاصة بـ {{ClientName}} وعدم الإفصاح عنها لأطراف ثالثة باستثناء ما يقتضيه القانون.", "Confidentiality", "ConsultingAgreement", true, false, true, "ar", null, 5, "System", "السرية" },
                    { 80, false, "تكون جميع التسليمات والأعمال التي ينشئها {{ConsultantName}} بموجب هذه الاتفاقية مملوكة لـ {{ClientName}} عند السداد الكامل.", "Intellectual Property", "ConsultingAgreement", true, false, true, "ar", null, 6, "System", "الملكية الفكرية" },
                    { 81, false, "خلال مدة الاتفاقية ولمدة سنة بعدها، لا يجوز لـ {{ConsultantName}} استقطاب موظفي {{ClientName}} أو عملائها.", "Non-Solicitation", "ConsultingAgreement", false, true, true, "ar", null, 7, "System", "عدم الاستقطاب" },
                    { 82, false, "لا يتحمل أي من الطرفين مسؤولية الأضرار غير المباشرة أو العرضية أو التبعية الناشئة عن هذه الاتفاقية.", "Liability", "ConsultingAgreement", true, false, true, "ar", null, 8, "System", "تحديد المسؤولية" }
                });

            migrationBuilder.InsertData(
                table: "Clauses",
                columns: new[] { "Id", "IsArchived", "BodyTemplate", "Category", "ContractType", "IsDefaultSelected", "IsOptional", "IsSystem", "LanguageCode", "NeedsLegalReview", "OwnerUserId", "SortOrder", "Source", "Title" },
                values: new object[] { 83, false, "تخضع هذه الاتفاقية لقوانين الاختصاص القضائي التالي: {{GoverningLaw}}.", "Governing Law", "ConsultingAgreement", true, false, true, "ar", true, null, 9, "System", "القانون الواجب التطبيق" });

            migrationBuilder.InsertData(
                table: "Clauses",
                columns: new[] { "Id", "IsArchived", "BodyTemplate", "Category", "ContractType", "IsDefaultSelected", "IsOptional", "IsSystem", "LanguageCode", "OwnerUserId", "SortOrder", "Source", "Title" },
                values: new object[] { 84, false, "تشكل هذه الاتفاقية الاتفاق الكامل بين الطرفين. ويجب أن تكون أي تعديلات كتابية وموقعة من الطرفين.", "Miscellaneous", "ConsultingAgreement", true, false, true, "ar", null, 10, "System", "أحكام متفرقة" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 55);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 56);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 57);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 58);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 59);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 60);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 61);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 62);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 63);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 64);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 65);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 66);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 67);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 68);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 69);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 70);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 71);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 72);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 73);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 74);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 75);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 76);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 77);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 78);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 79);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 80);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 81);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 82);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 83);

            migrationBuilder.DeleteData(
                table: "Clauses",
                keyColumn: "Id",
                keyValue: 84);
        }
    }
}
