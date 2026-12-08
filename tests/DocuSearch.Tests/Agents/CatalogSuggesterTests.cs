namespace DocuSearch.Tests.Agents;

/// <summary>AG-01: parser determinista de la ficha propuesta por el Catalogador.</summary>
public sealed class CatalogSuggesterTests
{
    private static readonly AppUser Manager = TestData.Manager;
    private static readonly DocumentItem Document = new()
    {
        InternalCode = "CAT-2026-0001", Title = "Título actual", Author = "Pruebas",
        Department = Manager.Department, Category = "Contrato", Confidentiality = "Uso Interno",
        ExecutiveSummary = "Resumen actual.", Keywords = ["actual"]
    };
    private static readonly List<string> Departments = TestData.Seed.Departments.Select(department => department.Name).ToList();

    private static CatalogSuggestion Parse(string json)
    {
        Assert.True(CatalogSuggester.TryParse(json, Document, Manager, Departments, out var suggestion, out var error), error);
        return suggestion;
    }

    [Fact]
    public void Interpreta_una_ficha_valida()
    {
        var suggestion = Parse("""{"title":"Contrato de servicios 2026","category":"Contrato","department":"Tecnología & TI","confidentiality":"Confidencial","keywords":["SLA","2026"],"summary":"Resumen propuesto.","confidence":0.82}""");
        Assert.Equal("Contrato de servicios 2026", suggestion.Title);
        Assert.Equal("Contrato", suggestion.Category);
        Assert.Equal("Tecnología & TI", suggestion.Department);
        Assert.Equal("Confidencial", suggestion.Confidentiality);
        Assert.Equal(["SLA", "2026"], suggestion.Keywords);
        Assert.True(suggestion.Confidence > 0.8);
    }

    [Fact]
    public void Conserva_valores_si_categoria_departamento_o_nivel_no_son_validos()
    {
        var suggestion = Parse("""{"title":"X","category":"Inexistente","department":"Inexistente","confidentiality":"Estrictamente Secreto","keywords":[],"summary":"","confidence":2}""");
        Assert.Equal(Document.Category, suggestion.Category);
        Assert.Equal(Document.Department, suggestion.Department);
        Assert.Equal(Document.Confidentiality, suggestion.Confidentiality);
        Assert.True(suggestion.Confidence <= 1);
        Assert.True(suggestion.Warnings.Count >= 3);
    }

    [Fact]
    public void Limita_palabras_clave_y_resumen()
    {
        var keywords = string.Join(",", Enumerable.Range(1, 12).Select(index => $"\"k{index}\""));
        var summary = new string('s', 1300);
        var suggestion = Parse($$"""{"title":"Título","category":"Contrato","department":"{{Manager.Department}}","confidentiality":"Uso Interno","keywords":[{{keywords}}],"summary":"{{summary}}","confidence":0.5}""");
        Assert.Equal(10, suggestion.Keywords.Count);
        Assert.True(suggestion.Summary.Length <= 1201);
        Assert.True(suggestion.Warnings.Count >= 2);
    }

    [Fact]
    public void Rechaza_JSON_invalido()
    {
        Assert.False(CatalogSuggester.TryParse("esto no es JSON", Document, Manager, Departments, out _, out var error));
        Assert.Contains("JSON", error);
    }

    [Fact]
    public void Tolera_el_JSON_envuelto_en_texto_o_bloque_de_codigo()
    {
        var suggestion = Parse("```json\n{\"title\":\"Propuesta\",\"category\":\"Contrato\",\"department\":\"Tecnología & TI\",\"confidentiality\":\"Uso Interno\",\"keywords\":[\"k\"],\"summary\":\"s\",\"confidence\":0.1}\n```");
        Assert.Equal("Propuesta", suggestion.Title);
        Assert.Equal(0.1, suggestion.Confidence, 3);
    }
}
