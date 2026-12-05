// Regresión de color-scheme y preferencia de tema.
// Requiere E2E_EMAIL / E2E_TOTP_SECRET.
const { test, expect } = require("@playwright/test");
const { login } = require("./auth");
test("el tema actualiza color-scheme y se conserva al recargar", async ({ page }) => {
  test.skip(!process.env.E2E_EMAIL || !process.env.E2E_TOTP_SECRET,
    "Configura E2E_EMAIL y E2E_TOTP_SECRET.");
  await login(page);
  await page.goto("/");
  const meta = page.locator('meta[name="color-scheme"]');
  await expect(meta).toHaveCount(1);

  const before = await page.evaluate(() =>
    document.querySelector('meta[name="color-scheme"]').content);
  expect(["light", "dark"]).toContain(before);

  await page.getByRole("button", { name: "Alternar modo claro u oscuro" }).click();
  const toggled = await page.evaluate(() =>
    document.querySelector('meta[name="color-scheme"]').content);
  expect(toggled).not.toBe(before);
  expect(toggled).toBe(await page.evaluate(() => document.documentElement.dataset.theme));

  await page.reload();
  await expect.poll(() => page.evaluate(() =>
    document.querySelector('meta[name="color-scheme"]').content)).toBe(toggled);
});
