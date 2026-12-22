// Takes the screenshots used in the manuals from a running Reconmap instance. See docs/README.md.
//
// Usage: node screenshot_script.js [--no-populate] [--only name,name...]

const { chromium } = require('playwright');
const { execFileSync } = require('child_process');
const { copyFile } = require('fs/promises');
const path = require('path');
const { parseArgs } = require('util');

const { values: options } = parseArgs({
    options: {
        'no-populate': { type: 'boolean', default: false },
        only: { type: 'string' },
    },
});

const appUrl = process.env.RECONMAP_URL ?? 'http://localhost:5500';
const apiUrl = process.env.RECONMAP_API_BASE_URL ?? 'http://localhost:5510/api';
const username = process.env.RECONMAP_USERNAME ?? 'admin';
const password = process.env.RECONMAP_PASSWORD ?? 'admin123';

const viewport = { width: 1600, height: 1000 };
const concurrency = 4;
const screenshotDir = path.resolve(__dirname, '../../pages/images/screenshots');
const populateScript = path.resolve(__dirname, '../../../testing/scripts/populate_demo.sh');

// Created by generate_demo_data.py, so their presence means the demo data was already imported.
const demoWebhookName = 'Ticketing sync';
const firstDemoId = 1000;
const demoRunnerName = /^runner-(eu-west|us-east|office)-\d+$/;

const tab = (name) => async (page) => {
    await page.locator('.tabs').getByRole('button', { name, exact: true }).click();
};

const openDialog = (buttonName) => async (page) => {
    await page.getByRole('button', { name: buttonName }).click();
    await page.locator('dialog[open]').waitFor();
};

// name: file name. url: string, or function of the demo items found in findDemoItems().
// prepare: actions to run once the page has loaded. take: replaces all of the above. fullPage: capture beyond the viewport.
const screenshots = [
    // Picture of the home page of the manuals and of the README
    { name: 'browser-preview', take: takeBrowserPreview },

    // Runners and scans
    { name: 'runners', url: '/runners' },
    { name: 'runner-details', url: (demo) => `/runners/${demo.runner.id}` },
    { name: 'runner-create', url: '/runners', prepare: openDialog(/New runner/) },
    {
        name: 'scan-run',
        url: '/scans/run-once',
        prepare: async (page, demo) => {
            await page.locator('.sidemenu-content-column select').first().selectOption(demo.project.id);
            await page.locator('.sidemenu-content-column input').first().fill('https://app.example.com');
        },
    },
    { name: 'scan-history', url: '/scans/runs' },
    { name: 'scan-details', url: (demo) => `/scans/runs/${demo.scan.id}` },
    { name: 'scan-schedules', url: '/scans/schedules' },
    { name: 'scan-import', url: '/scans/import' },

    // Workspace
    { name: 'dashboard', url: '/' },
    { name: 'dashboard-stats', url: '/', fullPage: true },
    { name: 'dashboard-configure', url: '/', prepare: tab('Configure') },
    { name: 'search-results', url: '/search/security' },
    { name: 'advanced-search', url: '/advanced-search' },
    { name: 'user-notifications', url: '/notifications' },
    {
        name: 'keyboard-shortcuts',
        url: '/projects',
        prepare: async (page) => {
            await page.keyboard.press('?');
            await page.locator('dialog[open]').waitFor();
        },
    },

    {
        name: 'markdown-support',
        url: '/findings/create',
        prepare: async (page) => {
            const editor = page.locator('.sidemenu-content-column textarea').first();
            await editor.fill('## SQL injection\n\nThe `q` parameter is **not sanitised**:\n\n1. Open `/search?q=test`\n2. Add a single quote\n3. The response contains a *database error*\n');
            await page.getByRole('button', { name: 'Preview', exact: true }).first().click();
        },
    },

    // Projects
    { name: 'projects', url: '/projects' },
    { name: 'project-templates', url: '/projects?isTemplate=true' },
    { name: 'project-create', url: '/projects/create' },
    { name: 'project-details', url: (demo) => `/projects/${demo.project.id}` },
    { name: 'project-tasks', url: (demo) => `/projects/${demo.project.id}`, prepare: tab('Tasks') },
    { name: 'project-assets', url: (demo) => `/projects/${demo.project.id}`, prepare: tab('Assets') },
    { name: 'project-repositories', url: (demo) => `/projects/${demo.project.id}`, prepare: tab('Repositories') },
    { name: 'project-findings', url: (demo) => `/projects/${demo.project.id}`, prepare: tab('Findings') },
    { name: 'project-comments', url: (demo) => `/projects/${demo.project.id}`, prepare: tab('Comments') },
    { name: 'project-attachments', url: (demo) => `/projects/${demo.project.id}`, prepare: tab('Attachments') },
    { name: 'project-reports', url: (demo) => `/projects/${demo.project.id}`, prepare: tab('Reports') },
    { name: 'project-membership', url: (demo) => `/projects/${demo.project.id}/membership` },
    { name: 'asset-details', url: (demo) => `/assets/${demo.asset.id}` },

    // Tasks
    { name: 'tasks', url: '/tasks' },
    { name: 'task-details', url: (demo) => `/tasks/${demo.task.id}` },

    // Findings
    { name: 'findings', url: '/findings' },
    { name: 'finding-details', url: (demo) => `/findings/${demo.finding.id}` },
    { name: 'finding-triage', url: (demo) => `/findings/${demo.finding.id}`, prepare: tab('Triage') },
    { name: 'finding-remediation', url: (demo) => `/findings/${demo.finding.id}`, prepare: tab('Remediation') },
    { name: 'finding-create', url: '/findings/create' },
    { name: 'finding-categories', url: '/findings/categories' },

    // Reports
    { name: 'saved-reports', url: '/reports' },
    { name: 'report-templates', url: '/reports/templates' },

    // Organisations
    { name: 'clients', url: '/organisations' },
    { name: 'client-form', url: '/organisations/create' },
    { name: 'client-contacts', url: (demo) => `/organisations/${demo.client.id}`, prepare: tab('Contacts') },

    // Settings
    { name: 'users', url: '/users' },
    { name: 'user-create', url: '/users/create' },
    { name: 'user-preferences', url: '/users/1/edit' },
    {
        name: 'user-preferences-light-theme',
        url: '/users/1/edit',
        // Changes the page only, not the saved preferences of the user.
        prepare: async (page) => {
            await page.locator('#theme').selectOption('light');
            await page.evaluate(() => document.documentElement.setAttribute('data-theme', 'light'));
        },
    },
    { name: 'custom-fields', url: '/settings/custom-fields' },
    { name: 'integrations', url: '/integrations/ticketing' },
    { name: 'webhooks', url: '/integrations/webhooks' },
    { name: 'api-tokens', url: '/integrations/api-tokens' },
    { name: 'mail-settings', url: '/system/mail-settings' },
    { name: 'ai-settings', url: '/system/ai-settings' },

    // Tools, help and support
    { name: 'export-data', url: '/system/export-data' },
    { name: 'import-data', url: '/system/import-data' },
    { name: 'system-health', url: '/system/health' },
    { name: 'system-usage', url: '/system/usage' },
    { name: 'command-catalog', url: '/system/commands' },
    { name: 'output-parsers', url: '/system/commands', prepare: tab('Output parsers') },
    { name: 'audit-log', url: (demo) => `/auditlog?page=${demo.auditLogPage}` },
    { name: 'support', url: '/support' },
];

// Waits until the page has made no API requests for a while. Playwright's 'networkidle' is not used because
// the notifications stream keeps a connection open.
function trackRequests(page) {
    const pending = new Set();
    let lastActivity = Date.now();
    const isData = (request) => ['fetch', 'xhr', 'script', 'image', 'document'].includes(request.resourceType())
        && !(request.headers().accept ?? '').includes('text/event-stream');
    const done = (request) => {
        if (pending.delete(request)) lastActivity = Date.now();
    };
    page.on('request', (request) => {
        if (!isData(request)) return;
        pending.add(request);
        lastActivity = Date.now();
    });
    page.on('requestfinished', done);
    page.on('requestfailed', done);

    return async function settle(quietMs = 700, timeoutMs = 20000) {
        lastActivity = Date.now();
        const deadline = Date.now() + timeoutMs;
        while (pending.size > 0 || Date.now() - lastActivity < quietMs) {
            if (Date.now() > deadline) {
                throw new Error(`Still loading: ${[...pending].map((request) => request.url()).join(', ')}`);
            }
            await page.waitForTimeout(50);
        }
        await page.evaluate(() => document.fonts.ready.then(() => undefined));
        // Charts are animated for a second and a half when they are first drawn.
        if (await page.locator('.recharts-wrapper').count() > 0) await page.waitForTimeout(1700);
    };
}

// Logs in and returns the bearer token the dashboard sends to the API. Every page load starts a new session,
// so later ones are answered with the first response, to not fill the audit log with logins.
async function login(context) {
    const page = await context.newPage();
    await page.goto(appUrl);
    await page.locator('#username').waitFor();
    if (wanted('auth-process-step1-login')) {
        await page.screenshot({ path: path.join(screenshotDir, 'auth-process-step1-login.png') });
    }
    await page.fill('#username', username);
    await page.fill('#password', password);
    const [response] = await Promise.all([
        page.waitForResponse((r) => r.url() === `${apiUrl}/sessions` && r.request().method() === 'POST'),
        page.click('#kc-login'),
    ]);
    if (!response.ok()) throw new Error(`The login failed: ${response.status()}`);
    const token = response.request().headers().authorization.replace(/^Bearer /, '');
    const session = { status: response.status(), headers: response.headers(), body: await response.text() };
    await context.route(`${apiUrl}/sessions`, (route) =>
        route.request().method() === 'POST' ? route.fulfill(session) : route.continue());
    await page.close();
    return token;
}

function apiClient(token) {
    return async (method, resource, body) => {
        const response = await fetch(`${apiUrl}${resource}`, {
            method,
            headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' },
            body: body && JSON.stringify(body),
        });
        if (!response.ok) throw new Error(`${method} ${resource}: ${response.status} ${await response.text()}`);
        const text = await response.text();
        return text ? JSON.parse(text) : null;
    };
}

async function populate(api, token) {
    const webhooks = await api('GET', '/webhooks');
    if (webhooks.some((webhook) => webhook.name === demoWebhookName)) {
        console.log('The demo data is already there.');
        return;
    }
    console.log('Importing the demo data...');
    const output = execFileSync(populateScript, ['--seed', '42'], {
        env: { ...process.env, RECONMAP_API_TOKEN: token, RECONMAP_API_URL: `${apiUrl}/system/data` },
        encoding: 'utf8',
    });
    if (/import failed/.test(output)) throw new Error(`Some demo data was not imported:\n${output}`);
}

// Finds demo items with enough content to illustrate each page.
async function findDemoItems(api) {
    const [projects, scans, runners, organisations] = await Promise.all([
        api('GET', '/projects?isTemplate=false&status=active&limit=100'),
        api('GET', '/scans?limit=100'),
        api('GET', '/runners'),
        api('GET', '/organisations'),
    ]);
    const demoProjects = projects.data.filter((project) => project.clientId !== null);
    const finished = scans.filter((scan) => scan.status === 'succeeded' && demoProjects.some((p) => p.id === scan.projectId));
    const scan = finished.sort((a, b) => b.tasks.length - a.tasks.length)[0];
    const project = demoProjects.find((p) => p.id === scan?.projectId);
    if (!project) throw new Error('No active demo project with a finished scan was found. Import the demo data first.');

    const [findings, tasks, assets] = await Promise.all([
        api('GET', `/findings?projectId=${project.id}&isTemplate=false`),
        api('GET', `/tasks?projectId=${project.id}`),
        api('GET', `/assets?projectId=${project.id}`),
    ]);
    const list = (response) => response.data ?? response;
    const demo = {
        project,
        scan,
        previewScan: scans.filter((s) => s.status === 'succeeded' && s.reportStatus === 'succeeded')
            .sort((a, b) => b.tasks.length - a.tasks.length || b.findingsFound - a.findingsFound)[0],
        runner: runners.find((runner) => demoRunnerName.test(runner.name) && runner.active),
        client: list(organisations).find((organisation) => organisation.id === project.clientId),
        finding: list(findings).sort((a, b) => (b.cvssScore ?? 0) - (a.cvssScore ?? 0))[0],
        task: list(tasks)[0],
        asset: list(assets).find((asset) => asset.type === 'url') ?? list(assets)[0],
        auditLogPage: await findDemoAuditLogPage(api),
    };
    for (const [type, item] of Object.entries(demo)) {
        if (!item) throw new Error(`No demo ${type} was found.`);
    }
    return demo;
}

// Newer entries, such as the logins of whoever runs this script, are listed before the demo ones.
async function findDemoAuditLogPage(api) {
    for (let page = 1, pageCount = 1; page <= pageCount; page++) {
        const response = await api('GET', `/auditlog?page=${page}`);
        pageCount = response.pageCount;
        if (response.data.length > 0 && response.data.every((entry) => entry.id >= firstDemoId)) return page;
    }
    return 1;
}

// Adds what the data importer doesn't support: code repositories, contacts and generated reports.
async function completeDemoItems(api, demo) {
    if ((await api('GET', `/repositories?projectId=${demo.project.id}`)).length === 0) {
        for (const name of ['storefront', 'payments-api']) {
            await api('POST', '/repositories', { projectId: demo.project.id, url: `https://github.com/example/${name}.git`, defaultBranch: 'main' });
        }
    }
    if ((await api('GET', `/organisations/${demo.client.id}/contacts`)).length === 0) {
        const contacts = [
            { type: 'general', name: 'Alex Morgan', role: 'Project manager', email: 'alex.morgan@example.com', phone: '+1 555 0100' },
            { type: 'technical', name: 'Sam Rivera', role: 'Security engineer', email: 'sam.rivera@example.com', phone: '+1 555 0101' },
        ];
        for (const contact of contacts) await api('POST', `/organisations/${demo.client.id}/contacts`, contact);
    }
    const hasFile = (report) => report.attachmentId !== null;
    const reportsUrl = `/reports?projectId=${demo.project.id}`;
    if (!(await api('GET', reportsUrl)).some(hasFile)) {
        const template = (await api('GET', '/reports/templates')).find((t) => t.clientFileName?.endsWith('.docx'));
        const versions = [['v1.0', 'First draft for internal review'], ['v1.1', 'Reviewed and sent to the client']];
        for (const [versionName, versionDescription] of versions) {
            await api('POST', '/reports', { projectId: demo.project.id, reportTemplateId: template.id, versionName, versionDescription });
        }
        const deadline = Date.now() + 30000;
        while ((await api('GET', reportsUrl)).filter(hasFile).length < versions.length) {
            if (Date.now() > deadline) throw new Error('The demo reports were not generated in time.');
            await new Promise((resolve) => setTimeout(resolve, 500));
        }
    }
}

// The screenshots are published, so runners other than the demo ones (host names, private IPs) are left out.
// Enabled demo runners are shown as online, although nothing pings on their behalf after the import.
async function showDemoRunnersOnly(context) {
    await context.route(/\/api\/runners(\/\d+)?(\?.*)?$/, async (route) => {
        if (route.request().method() !== 'GET') return route.fallback();
        const response = await route.fetch();
        if (!response.ok()) return route.fulfill({ response });
        const ping = (runner) => (runner.active ? { ...runner, lastPingAt: new Date().toISOString() } : runner);
        const json = await response.json();
        await route.fulfill({
            response,
            json: Array.isArray(json) ? json.filter((runner) => demoRunnerName.test(runner.name)).map(ping) : ping(json),
        });
    });
}

// Names come from Keycloak, where the demo users don't exist, so they are shown without one. This fills in names
// for them in the API responses only: no accounts are created.
async function nameDemoUsers(context) {
    const firstNames = ['Alex', 'Sam', 'Robin', 'Jordan', 'Taylor', 'Casey', 'Morgan', 'Jamie'];
    const lastNames = ['Rivera', 'Chen', 'Okafor', 'Novak', 'Silva', 'Haddad', 'Larsen'];
    const fill = (value) => {
        if (value === null || typeof value !== 'object') return;
        const id = value.userId ?? value.id;
        if (value.fullName === '' && id >= firstDemoId) {
            const firstName = firstNames[id % firstNames.length];
            const lastName = lastNames[id % lastNames.length];
            const demoUsername = `${firstName}.${lastName}`.toLowerCase();
            Object.assign(value, { firstName, lastName, fullName: `${firstName} ${lastName}`, username: demoUsername, email: `${demoUsername}@example.com` });
        }
        Object.values(value).forEach(fill);
    };
    await context.route(/\/api\/(users|projects|tasks|findings|comments|auditlog|organisations)\b/, async (route) => {
        if (route.request().method() !== 'GET') return route.fallback();
        const response = await route.fetch();
        if (!(response.headers()['content-type'] ?? '').includes('json')) return route.fulfill({ response });
        const json = await response.json();
        fill(json);
        await route.fulfill({ response, json });
    });
}

async function openPage(page, url) {
    const settle = trackRequests(page);
    await page.goto(`${appUrl}${url}`);
    await page.locator('nav.navbar').waitFor();
    await settle();
    return settle;
}

// Composes a browser window showing a scan, with two dashboard widgets in front of it. The background is
// transparent, because the manuals have a light and a dark theme.
async function takeBrowserPreview(context, demo) {
    const scanPage = await context.newPage();
    const dashboardPage = await context.newPage();
    const canvas = await context.newPage();
    try {
        await scanPage.setViewportSize({ width: 1600, height: 1050 });
        await Promise.all([openPage(scanPage, `/scans/runs/${demo.previewScan.id}`), openPage(dashboardPage, '/')]);

        const widget = async (title, width, zoom) => {
            const heading = dashboardPage.getByText(title, { exact: true });
            const card = dashboardPage.locator('.fixed-grid > .grid > *').filter({ has: heading });
            // Only as tall as its content, instead of as tall as the other widgets in its row.
            await card.evaluate((element, style) => {
                Object.assign(element.style, { ...style, height: 'max-content', alignSelf: 'start' });
            }, { width: `${width}px`, zoom: `${zoom}` });
            return card.screenshot({ animations: 'disabled' });
        };
        const scan = await scanPage.screenshot({ animations: 'disabled' });
        const risks = await widget('Findings by risk', 410, 0.88);
        const findings = await widget('Recent findings', 590, 1.1);

        const src = (image) => `data:image/png;base64,${image.toString('base64')}`;
        await canvas.setViewportSize({ width: 1800, height: 1250 });
        await canvas.setContent(`
            <style>
                body { margin: 0; background: transparent; }
                #preview { position: relative; width: 1800px; height: 1250px; }
                #preview > * { position: absolute; box-shadow: 0 24px 48px rgb(0 0 0 / 45%); }
                .window { top: 30px; left: 100px; width: 1600px; border-radius: 14px; overflow: hidden; outline: 1px solid #4a5165; }
                .bar { display: flex; align-items: center; gap: 10px; height: 46px; padding: 0 18px; background: #232733; }
                .bar i { width: 14px; height: 14px; border-radius: 50%; }
                .window img { display: block; width: 100%; }
                .card { border-radius: 16px; outline: 1px solid #4a5165; }
            </style>
            <div id="preview">
                <div class="window">
                    <div class="bar"><i style="background:#ff5f57"></i><i style="background:#febc2e"></i><i style="background:#28c840"></i></div>
                    <img src="${src(scan)}">
                </div>
                <img class="card" style="left: 34px; top: 700px" src="${src(risks)}">
                <img class="card" style="right: 30px; top: 800px" src="${src(findings)}">
            </div>`, { waitUntil: 'load' });
        const preview = path.join(screenshotDir, '..', 'browser-preview.png');
        await canvas.screenshot({ path: preview, omitBackground: true });
        // The README of the repository shows the same picture.
        await copyFile(preview, path.resolve(__dirname, '../../images/screenshot.png'));
        console.log('Saved browser-preview.png');
    } finally {
        await Promise.all([scanPage.close(), dashboardPage.close(), canvas.close()]);
    }
}

async function takeScreenshot(context, screenshot, demo) {
    if (screenshot.take) return screenshot.take(context, demo);
    const page = await context.newPage();
    try {
        const settle = await openPage(page, typeof screenshot.url === 'function' ? screenshot.url(demo) : screenshot.url);
        if (screenshot.prepare) {
            await screenshot.prepare(page, demo);
            await settle();
        }
        await page.screenshot({
            path: path.join(screenshotDir, `${screenshot.name}.png`),
            fullPage: screenshot.fullPage ?? false,
            animations: 'disabled',
        });
        console.log(`Saved ${screenshot.name}.png`);
    } finally {
        await page.close();
    }
}

const only = options.only?.split(',');
const wanted = (name) => !only || only.includes(name);

async function main() {
    const unknown = only?.filter((name) => name !== 'auth-process-step1-login' && !screenshots.some((s) => s.name === name)) ?? [];
    if (unknown.length > 0) throw new Error(`Unknown screenshots: ${unknown.join(', ')}`);

    const browser = await chromium.launch();
    try {
        const context = await browser.newContext({ viewport, colorScheme: 'dark', locale: 'en-GB', timezoneId: 'UTC', reducedMotion: 'reduce' });
        const token = await login(context);
        const api = apiClient(token);
        if (!options['no-populate']) await populate(api, token);
        const demo = await findDemoItems(api);
        if (!options['no-populate']) await completeDemoItems(api, demo);
        await showDemoRunnersOnly(context);
        await nameDemoUsers(context);

        const queue = screenshots.filter((screenshot) => wanted(screenshot.name));
        const failures = [];
        const worker = async () => {
            for (let screenshot = queue.shift(); screenshot; screenshot = queue.shift()) {
                try {
                    await takeScreenshot(context, screenshot, demo);
                } catch (error) {
                    failures.push(screenshot.name);
                    console.error(`Failed ${screenshot.name}: ${error.message}`);
                }
            }
        };
        await Promise.all(Array.from({ length: concurrency }, worker));
        if (failures.length > 0) throw new Error(`${failures.length} screenshots failed: ${failures.join(', ')}`);
    } finally {
        await browser.close();
    }
}

main().catch((error) => {
    console.error(error.message);
    process.exitCode = 1;
});
