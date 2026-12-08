namespace DocuSearch.Tests.Agents;

/// <summary>AG-10: inspector determinista de calidad documental.</summary>
public sealed class DocumentInspectorTests
{
    private static readonly DocumentItem Good = new()
    {
        InternalCode = "INS-2026-0001", Title = "Expediente íntegro", Author = "Pruebas",
        Department = "Tecnología & TI", Category = "Contrato", Confidentiality = "Uso Interno",
        HasOriginal = true, Sha256Hash = "aaa", OcrStatus = "Completado",
        ExecutiveSummary = "Resumen de prueba.", Keywords = ["calidad"]
    };
    private static readonly DocumentItem Bad = new()
    {
        InternalCode = "INS-2026-0002", Title = "", Author = "", Department = "Tecnología & TI",
        Category = "", Confidentiality = "Uso Interno", HasOriginal = false, Sha256Hash = "aaa",
        OcrStatus = "Requiere OCR", ExecutiveSummary = "", Keywords = []
    };
    private static readonly List<DocumentItem> Documents = [Good, Bad];
    private static readonly DocumentInspectionReport Report =
        DocumentInspector.Analyze(Documents, new Dictionary<string, string> { [Good.Id] = "bbb" });

    [Fact]
    public void Cuenta_OCR_originales_metadatos_e_integridad()
    {
        Assert.Equal(2, Report.TotalDocuments);
        Assert.Equal(1, Report.OcrPending);
        Assert.Equal(1, Report.MissingOriginals);
        Assert.Equal(1, Report.MetadataGaps);
        Assert.Equal(1, Report.IntegrityMismatches);
        Assert.Contains(Report.Findings, finding => finding.Kind == "integrity" && finding.Severity == "error");
        Assert.Contains(Report.Findings, finding => finding.Kind == "ocr");
        Assert.Contains(Report.Findings, finding => finding.Kind == "missing_original");
    }

    [Fact]
    public void Detecta_duplicados_por_SHA256()
    {
        Assert.Contains("INS-2026-0001", Assert.Single(Report.Duplicates).DocumentCodes);
        Assert.Contains(Report.Findings, finding => finding.Kind == "duplicate");
    }

    [Fact]
    public void No_verifica_integridad_si_no_se_piden_hashes()
    {
        var report = DocumentInspector.Analyze(Documents);
        Assert.Equal(0, report.IntegrityMismatches);
        Assert.DoesNotContain(report.Findings, finding => finding.Kind == "integrity");
    }

    [Fact]
    public void Detalla_los_metadatos_incompletos()
    {
        var metadata = Report.Findings.First(finding => finding.Kind == "metadata");
        Assert.Equal("INS-2026-0002", metadata.DocumentCode);
        Assert.Contains("título", metadata.Detail);
        Assert.Contains("palabras clave", metadata.Detail);
    }

    [Fact]
    public void Informe_vacio_sin_documentos()
    {
        var empty = DocumentInspector.Analyze([]);
        Assert.Equal(0, empty.TotalDocuments);
        Assert.Empty(empty.Findings);
        Assert.Empty(empty.Duplicates);
    }
}
