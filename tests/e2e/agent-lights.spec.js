// Pruebas E2E del indicador de agentes.
// Requiere: app levantada, OpenCode/DeepSeek disponible y variables:
//   E2E_EMAIL, E2E_TOTP_SECRET
// No contiene credenciales ni secretos.
const { test, expect } = require("@playwright/test");
const { login: loginSession } = require("./auth");

async function login(page) {
  await loginSession(page);
  await page.goto("/search");
  await expect(page.getByRole("button", { name: /Asistente IA/i })).toBeVisible({ timeout: 30_000 });
}

async function openAssistant(page) {
  await page.getByRole("button", { name: /Asistente IA/i }).click();
  await expect(page.locator(".agent-status-button")).toBeVisible({ timeout: 30_000 });
  await expect(page.locator("textarea")).toBeVisible();
}

async function ask(page, question) {
  await page.locator("textarea").fill(question);
  await page.getByRole("button", { name: /^Consultar$/ }).click();
}

test.describe.configure({ mode: "serial" });

test.beforeEach(async ({ page }) => {
  await login(page);
  await openAssistant(page);
});

test("resumen activa 3 agentes, colores distintos y modal visible", async ({ page }) => {
  await ask(page, "genera un resumen de la documentacion de Mesopotamia");

  // Mientras el pipeline está ejecutándose, el botón debe indicarlo.
  await expect(page.locator(".agent-status-button")).toHaveClass(/running/, { timeout: 20_000 });
  await expect(page.locator(".agent-status-button")).toContainText(/Ejecutando agentes/i);

  // El resumen de LangGraph debe terminar con 3 agentes.
  await expect(page.locator(".agent-status-button")).toContainText(/3 agentes/i, { timeout: 210_000 });
  await expect(page.locator(".agent-status-button .agent-lights i.on")).toHaveCount(3);

  const colors = await page.locator(".agent-status-button .agent-lights i.on").evaluateAll((nodes) =>
    nodes.map((node) => getComputedStyle(node).backgroundColor));
  expect(new Set(colors).size).toBe(3);

  await page.locator(".agent-status-button").click();
  const panel = page.locator(".agent-dialog");
  await expect(panel).toBeVisible();
  await expect(page.locator(".agent-panel")).toBeVisible();
  await expect(page.locator(".agent-run-card")).toHaveCount(3);
  await expect(page.locator(".agent-run-card.on")).toHaveCount(3);
  await expect(page.locator(".agent-run-card")).toContainText([
    /Recuperador/,
    /Redactor/,
    /Verificador/
  ]);

  await page.getByRole("button", { name: "Cerrar panel de agentes" }).click();
  await expect(panel).toBeHidden();
});

test("una consulta normal muestra un solo agente", async ({ page }) => {
  await ask(page, "¿Cuántos documentos hay?");
  await expect(page.locator(".chat-turn.assistant .answer-body")).toBeVisible({ timeout: 60_000 });
  await expect(page.locator(".agent-status-button")).toContainText(/1 agente/i, { timeout: 30_000 });
  await expect(page.locator(".agent-status-button .agent-lights i.on")).toHaveCount(1);
});
