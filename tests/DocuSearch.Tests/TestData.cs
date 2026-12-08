using DocuSearch.Data;

namespace DocuSearch.Tests;

/// <summary>Usuarios y departamentos de ejemplo, los mismos que usan los checks de tests/Program.cs.</summary>
public static class TestData
{
    public static SeedData Seed { get; } = DatabaseSetup.ReadSeed();
    public static AppUser Admin => Seed.Users.Single(user => user.Role == "admin_general");
    public static AppUser Manager => Seed.Users.Single(user => user.Role == "gestor_documental");

    /// <summary>La semilla solo trae tres cuentas; el consultor es un fixture en memoria.</summary>
    public static AppUser Consultant { get; } = new()
    {
        Id = "chk-consultor", Name = "Consultor de prueba", Email = "consultor.checks@example.test",
        Role = "consultor", Department = "Recursos Humanos", Status = "Activo"
    };
}
