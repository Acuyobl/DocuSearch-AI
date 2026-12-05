// Página web independiente: buscador + asistente.
const { test, expect } = require("@playwright/test");
const { login } = require("./auth");
test("la página Web permite buscar y usar el asistente", async ({ page }) => {
  test.skip(!process.env.E2E_EMAIL || !process.env.E2E_TOTP_SECRET,
    "Configura E2E_EMAIL y E2E_TOTP_SECRET.");
  await login(page);
  await page.goto("/web");
  await expect(page.locator(".web-topbar")).toBeVisible();
  await expect(page.locator(".web-connected")).toContainText("Conectado");
  await expect(page.locator(".web-user")).toBeVisible();
  await expect(page.getByRole("link", { name: /Volver al panel/i })).toHaveCount(0);
  await expect(page.locator(".web-sidebar")).toBeVisible();
  await expect(page.locator(".agent-status-button")).toBeVisible();
  await expect(page.locator("textarea")).toBeVisible();
  await expect(page.locator(".engine-status")).toBeHidden();
  await expect(page.locator(".assistant-title")).toBeHidden();
  await expect(page.locator(".search-panel")).toBeHidden();
  await expect(page.locator(".search-hero h1")).toBeHidden();
  await expect(page.locator(".search-modes")).toBeHidden();

  // El compositor queda por encima de la conversación, tipo buscador.
  const composerBox = await page.locator("form.chat-composer").boundingBox();
  const conversationBox = await page.locator(".conversation").boundingBox();
  expect(composerBox.y).toBeLessThan(conversationBox.y);
  await expect(page.locator(".conversation")).toHaveCSS("border-top-width", "0px");

  // Al forzar overflow, el composer pasa a fijo abajo.
  await page.evaluate(() => {
    const conversation = document.querySelector(".conversation");
    if (conversation) conversation.style.minHeight = "1400px";
  });
  await expect(page.locator(".web-shell")).toHaveClass(/web-scroll/);
  await expect(page.locator("form.chat-composer")).toHaveCSS("position", "fixed");

  // Menú lateral: cambiar de modo y ocultarlo.
  await page.locator(".web-sidebar").getByRole("button", { name: "Documentos" }).click();
  await expect(page.locator(".central-search input")).toBeVisible();
  await page.locator(".web-sidebar").getByRole("button", { name: "Asistente" }).click();
  await expect(page.locator("textarea")).toBeVisible();
  await page.locator(".web-sidebar-toggle").click();
  await expect(page.locator(".web-sidebar")).toHaveClass(/collapsed/);

  // Y el asistente responde desde la página independiente.
  await page.locator("textarea").fill("¿Cuántos documentos hay?");
  await page.getByRole("button", { name: /^Consultar$/ }).click();
  await expect(page.locator(".chat-turn.assistant .answer-body")).toBeVisible({ timeout: 90_000 });
  await expect.poll(() => page.evaluate(() => window.scrollY), { timeout: 10_000 }).toBeGreaterThan(0);

  const clear = page.getByRole("button", { name: "Limpiar conversación" });
  await expect(clear).toBeVisible();
  await clear.click();
  await expect(page.locator(".chat-turn")).toHaveCount(0);

  await page.goto("/rbac");
  const web = page.getByRole("link", { name: /Web/i });
  await expect(web).toBeVisible();
  await expect(web).toHaveAttribute("href", "/web");
});
