// Regresión de tabla ordenable en Gestión documental.
const { test, expect } = require("@playwright/test");
const { login } = require("./auth");
test("la tabla de documentos ordena por encabezado y expone aria-sort", async ({ page }) => {
  test.skip(!process.env.E2E_EMAIL || !process.env.E2E_TOTP_SECRET,
    "Configura E2E_EMAIL y E2E_TOTP_SECRET.");
  await login(page);
  await page.goto("/management");

  const header = page.getByRole("button", { name: /Código \/ Título/i });
  await expect(header).toBeVisible();
  const th = header.locator("xpath=ancestor::th");
  await expect(th).toHaveAttribute("aria-sort", "none");

  await header.click();
  await expect(th).toHaveAttribute("aria-sort", "ascending");
  await header.click();
  await expect(th).toHaveAttribute("aria-sort", "descending");
});
