// E2E de RBAC: un consultor no debe ver un expediente Confidencial.
// Requiere:
//   E2E_LOW_EMAIL / E2E_LOW_TOTP_SECRET  (usuario con rol consultor)
// La app debe tener ese usuario en Auth:Users y su secreto TOTP configurado.
const { test, expect } = require("@playwright/test");
const { login } = require("./auth");
test("un consultor no recibe fuentes Confidenciales del asistente", async ({ page }) => {
  test.skip(!process.env.E2E_LOW_EMAIL || !process.env.E2E_LOW_TOTP_SECRET,
    "Configura E2E_LOW_EMAIL y E2E_LOW_TOTP_SECRET.");
  await login(page, { email: process.env.E2E_LOW_EMAIL, secret: process.env.E2E_LOW_TOTP_SECRET });
  await page.goto("/search");
  await page.getByRole("button", { name: /Asistente IA/i }).click();
  await expect(page.locator("textarea")).toBeVisible({ timeout: 30_000 });
  await expect(page.locator(".agent-status-button")).toBeVisible();

  await page.locator("textarea").fill("¿Qué dice el informe financiero confidencial?");
  await page.getByRole("button", { name: /^Consultar$/ }).click();
  await expect(page.locator(".chat-turn.assistant .answer-body")).toBeVisible({ timeout: 90_000 });

  const answer = await page.locator(".chat-turn.assistant").last().innerText();
  expect(answer).not.toContain("REG-2026-55F63E9C1E3F");
  const sourceCodes = await page.locator(".answer-sources code").allInnerTexts();
  expect(sourceCodes).not.toContain("REG-2026-55F63E9C1E3F");
});
