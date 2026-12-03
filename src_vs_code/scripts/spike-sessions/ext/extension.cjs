'use strict';
// The thin extension that runs the spike driver inside an extension host. It is copied with driver.mjs, mcpStdio.mjs, results.mjs and a
// config.json into a run folder by start.mjs and loaded with --extensionDevelopmentPath. It does nothing without config.json.
const fs = require('node:fs');
const path = require('node:path');
const vscode = require('vscode');

let running = false;

async function run() {
  if (running) {
    return;
  }
  const configPath = path.join(__dirname, 'config.json');
  if (!fs.existsSync(configPath)) {
    void vscode.window.showWarningMessage('coai spike: no config.json beside the extension. Start it with start.mjs.');

    return;
  }
  running = true;
  const config = JSON.parse(fs.readFileSync(configPath, 'utf8'));
  const { runSpike } = await import(require('node:url').pathToFileURL(path.join(__dirname, 'driver.mjs')).href);
  const { render } = await import(require('node:url').pathToFileURL(path.join(__dirname, 'results.mjs')).href);
  const out = vscode.window.createOutputChannel('coai spike');
  const results = { label: config.label, startedAt: new Date().toISOString(), host: {}, facts: {} };
  const save = async () => {
    fs.writeFileSync(`${config.outBase}.json`, JSON.stringify(results, null, 2));
    fs.writeFileSync(`${config.outBase}.md`, render(results));
  };
  const ui = {
    tell: (text) => { out.appendLine(text); out.show(true); void vscode.window.showInformationMessage(text); },
    choose: async (question, options) => vscode.window.showQuickPick(options, { placeHolder: question, ignoreFocusOut: true }),
  };
  try {
    await runSpike({ vscode, ui, config, results, save });
    void vscode.window.showInformationMessage(`coai spike finished. Results: ${config.outBase}.md`);
  } catch (reason) {
    results.fatal = reason instanceof Error ? reason.message : String(reason);
    results.finishedAt = new Date().toISOString();
    await save();
    void vscode.window.showErrorMessage(`coai spike stopped: ${results.fatal}`);
  } finally {
    running = false;
  }
}

function activate(context) {
  context.subscriptions.push(vscode.commands.registerCommand('coaiSpike.run', run));
  setTimeout(() => { void run(); }, 4000);
}

function deactivate() {}

module.exports = { activate, deactivate };
