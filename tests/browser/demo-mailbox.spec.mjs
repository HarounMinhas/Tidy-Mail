import { test, expect } from '@playwright/test';

const capture = (page, name) => page.screenshot({ path: 'test-results/mockup-' + name + '.png', fullPage: true });
const nav = (page, name) => page.getByRole('navigation', { name: 'Workspace sections' }).getByRole('button', { name, exact: true });

async function scanDemo(page, who) {
  // The app must not depend on Bootstrap, a font provider, or any external CDN.
  await page.route('**/*', route => {
    const url = new URL(route.request().url());
    return url.hostname === '127.0.0.1' ? route.continue() : route.abort();
  });
  await page.goto('/');
  await expect(page.getByText(/DEMO MODE.*synthetic data only/i)).toBeVisible();
  await page.getByRole('link', { name: 'Open demo ' + who }).click();
  await expect(page).toHaveURL(/\/overview$/);
  await expect(page.getByRole('button', { name: 'Leave demo' })).toBeVisible();
  await expect(page.getByText(/Demo mailbox.*fake Gmail data/i)).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Scanning your mailbox' })).toBeVisible();
  await expect(page.getByRole('progressbar', { name: 'Mailbox scan progress' })).toBeVisible();
  await capture(page, 'scan-' + who.toLowerCase());

  const scanLogs = [];
  page.on('console', message => {
    if (message.text().includes('[TidyMail:scan]')) scanLogs.push(message.text());
  });
  await page.getByRole('button', { name: 'Start scan', exact: true }).click();
  const openDashboard = page.getByRole('button', { name: 'Continue to dashboard' });
  await expect(openDashboard).toBeEnabled();
  await expect.poll(() => scanLogs.some(line => line.includes('Start scan requested'))).toBe(true);
  await expect.poll(() => scanLogs.some(line => line.includes('Mailbox scan complete') && line.includes('scanned=48'))).toBe(true);
  expect(scanLogs.join('\n')).not.toContain('user:demo-');
  await openDashboard.click();
  await expect(page.getByRole('heading', { name: 'Mailbox overview', exact: true })).toBeVisible();
  await expect(page.locator('.tm-stat-card').first()).toContainText('48');

  const css = await page.request.get('/css/site.css?v=mockup-v4-avatars');
  expect(css.ok()).toBe(true);
  expect(await css.text()).toContain('.tm-shell');
  await expect(page.locator('.tm-shell')).toHaveCSS('display', 'grid');
  await expect(page.locator('.tm-stats-grid').first()).toHaveCSS('display', 'grid');
  await expect(page.getByRole('navigation', { name: 'Workspace sections' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Rescan mailbox' })).toBeVisible();
  // Brand and initials branches both render from the same existing metadata.
  const logo = page.locator('.tm-sender-avatar img[src="images/senders/github.svg"]').first();
  await expect(logo).toBeVisible();
  await expect.poll(() => logo.evaluate(img => img.complete && img.naturalWidth > 0)).toBe(true);
  await expect(page.locator('.tm-avatar-initials').first()).toBeVisible();
  await capture(page, 'dashboard-' + who.toLowerCase());
}

test('mockup screens and safe Gmail actions with isolated synthetic accounts', async ({ browser }) => {
  const aliceContext = await browser.newContext({ viewport: { width: 1408, height: 1056 } });
  const bobContext = await browser.newContext({ viewport: { width: 1408, height: 1056 } });
  const alice = await aliceContext.newPage();
  const bob = await bobContext.newPage();
  try {
    await scanDemo(alice, 'Alice');

    await nav(alice, 'Suggestions').click();
    await expect(alice.getByRole('heading', { name: 'Cleanup suggestions', exact: true })).toBeVisible();
    await expect(alice.locator('.tm-suggestion-full').first()).toBeVisible();
    await capture(alice, 'suggestions');

    await nav(alice, 'Senders').click();
    const github = alice.locator('tr').filter({ hasText: 'notifications@github.com' });
    await expect(github.locator('.tm-avatar-brand img')).toBeVisible();
    await github.getByRole('button', { name: 'View messages' }).click();
    await expect(alice.locator('.tm-sender-heading img[src="images/senders/github.svg"]')).toBeVisible();
    await capture(alice, 'sender-logo');
    // Simulate an unavailable local asset in a fresh component and check its fallback.
    await alice.route('**/images/senders/github.svg', route => route.abort());
    await nav(alice, 'Results').click();
    await expect(alice.locator('.tm-results-table tbody tr').first()).toBeVisible();
    await expect(alice.locator('.tm-results-table tbody tr').filter({ hasText: 'notifications@github.com' }).first().locator('.tm-avatar-initials')).toBeVisible();
    await alice.unroute('**/images/senders/github.svg');
    await nav(alice, 'Dashboard').click();
    await nav(alice, 'Results').click();
    await expect(alice.getByRole('heading', { name: 'Filtered results' })).toBeVisible();
    await expect(alice.locator('.tm-results-table tbody tr').first()).toBeVisible();
    await expect(alice.getByRole('button', { name: 'Move to Trash', exact: true })).toBeDisabled();
    await alice.getByLabel('Read status', { exact: true }).selectOption('unread');
    await alice.getByRole('button', { name: 'Apply filters' }).click();
    await expect(alice.locator('.tm-applied-filters')).toContainText('Unread');
    await expect(alice.locator('.tm-results-table tbody .tm-status-label').first()).toContainText('Unread');
    await capture(alice, 'filtered-results');
    await alice.getByRole('button', { name: 'Clear all filters' }).click();
    await expect(alice.locator('.tm-selection-count')).toContainText('48 emails matched');
    await alice.getByLabel('Rows per page:').selectOption('10');
    await expect(alice.locator('.tm-results-table tbody tr')).toHaveCount(10);
    await alice.getByRole('button', { name: 'Next page' }).click();
    await expect(alice.locator('.tm-pagination')).toContainText('11–20');

    await nav(alice, 'Dashboard').click();
    await alice.getByRole('button', { name: 'View', exact: true }).first().click();
    await expect(alice.getByRole('heading', { name: 'Sender details', exact: true })).toBeVisible();
    await expect(alice.locator('.tm-sender-stats .tm-stat-card').first()).toContainText('8');
    await expect(alice.locator('.tm-results-table tbody tr')).toHaveCount(8);
    await capture(alice, 'sender-details');

    await alice.getByRole('button', { name: 'Select all matching filter' }).click();
    await expect(alice.locator('.tm-selection-count')).toContainText('8 selected');

    // The label modal has separate existing and create flows. Cancel means no Gmail write.
    await alice.getByRole('button', { name: 'Move to label', exact: true }).click();
    const labelDialog = alice.getByRole('dialog', { name: 'Preview: Move to label' });
    await expect(labelDialog).toBeVisible();
    await expect(labelDialog.getByRole('button', { name: 'Confirm action' })).toBeDisabled();
    await expect(labelDialog.getByRole('radio', { name: 'Projects' })).toBeVisible();
    await capture(alice, 'move-to-label');
    await labelDialog.getByRole('button', { name: 'Create new label' }).click();
    await labelDialog.getByLabel('New label name').fill('Test label (not saved)');
    await expect(labelDialog.getByRole('button', { name: 'Confirm action' })).toBeEnabled();
    await labelDialog.getByRole('button', { name: 'Cancel', exact: true }).click();
    await expect(labelDialog).not.toBeVisible();

    await alice.getByRole('button', { name: 'Archive', exact: true }).click();
    const archiveDialog = alice.getByRole('dialog', { name: 'Preview: Archive selected emails' });
    await expect(archiveDialog).toBeVisible();
    await expect(archiveDialog.locator('.tm-preview-number')).toHaveText('8');
    await capture(alice, 'preview-action');
    await alice.keyboard.press('Escape');
    await expect(archiveDialog).not.toBeVisible();

    // A destructive action is limited to the eight messages from the exact sender.
    await alice.getByRole('button', { name: 'Move to Trash', exact: true }).click();
    const trashDialog = alice.getByRole('dialog', { name: 'Preview: Move to Trash' });
    await expect(trashDialog).toBeVisible();
    const riskAck = trashDialog.getByLabel(/I reviewed the potentially important messages/);
    if (await riskAck.count()) {
      await expect(trashDialog.getByRole('button', { name: 'Confirm action' })).toBeDisabled();
      await riskAck.check();
    }
    await trashDialog.getByRole('button', { name: 'Confirm action' }).click();
    await expect(alice.getByRole('heading', { name: 'Action completed', exact: true })).toBeVisible();
    await expect(alice.locator('.tm-action-summary .tm-text-success strong')).toHaveText('8');
    await expect(alice.locator('.tm-action-summary .tm-text-danger strong')).toHaveText('0');
    await expect(alice.locator('.tm-action-stats .tm-stat-card').first()).toContainText('40');
    await expect(alice.locator('.tm-action-history tbody tr')).toHaveCount(1);
    await capture(alice, 'action-completed');

    await nav(alice, 'Settings').click();
    await expect(alice.getByRole('heading', { name: 'Settings', exact: true })).toBeVisible();
    await nav(alice, 'Dashboard').click();
    await expect(alice.locator('.tm-stat-card').first()).toContainText('40');
    await alice.setViewportSize({ width: 390, height: 844 });
    await capture(alice, 'mobile-dashboard');
    await expect.poll(() => alice.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBe(true);

    await scanDemo(bob, 'Bob');
    await expect(bob.locator('.tm-stat-card').first()).toContainText('48');
    await expect(bob.getByText(/user:demo-bob/)).toBeVisible();
  } finally {
    await aliceContext.close();
    await bobContext.close();
  }
});
