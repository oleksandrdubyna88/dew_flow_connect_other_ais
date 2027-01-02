/** A run has no page of its own: a drawing of its steps, and a drawing of the talk in which an AI starts it. The states of the stories are the words of the server (`WorkTaskStates`). */
export const TALK = `
  .term { width: 800px; background: #181818; border: 1px solid #3c3c3c; font: 13.5px/1.65 var(--vscode-editor-font-family, monospace); padding: 14px 18px; box-sizing: border-box; color: #ccc; white-space: pre-wrap; }
  .term p { margin: 0 0 10px; } .me { background: #2a2d2e; padding: 2px 8px; } .dim { color: #8f8f8f; } .ok { color: #89d185; } .red { color: #f48771; } .blue { color: #4daafc; }`;
const FLOW = `
  .flow { display: inline-flex; align-items: stretch; padding: 14px 10px; } .step { box-sizing: border-box; width: 142px; border: 1px solid #4a4a4a; border-radius: 6px; background: #252526; padding: 10px 11px; line-height: 1.45; } .step b { display: block; color: #fff; margin-bottom: 4px; }
  .step.end { border-color: #89d185; } .arrow { align-self: center; padding: 0 7px; color: #9d9d9d; font-size: 18px; } small { color: #a8a8a8; font-size: 12px; }`;

export async function pictures(kit) {
  const steps = [
    ['A story', 'from your plan, when nothing before it is missing'], ['A model writes it', 'in a folder and a branch of its own'], ['Your checks run', 'the model repairs what fails, a few times'],
    ['Other models review', 'their findings are answered'], ['Checked together', 'with the stories that are there already'], ['The branch', 'work/shop/epoch-1'],
  ];
  const flow = steps.map(([name, what], at) => `<div class="step${at === steps.length - 1 ? ' end' : ''}"><b>${name}</b><small>${what}</small></div>`).join('<div class="arrow">→</div>');
  const talk = `<p><span class="me">&gt; Build epoch 1 of the plan with coai start_work. At most two at the same time.</span></p><p>● <span class="blue">coai</span> start_work\n  The run r20260615080000-1a2b3c4d has started.\n  It builds four stories on the branch work/shop/epoch-1.</p><p><span class="me">&gt; How far is the run?</span></p><p>● <span class="blue">coai</span> work_status\n  The total is right after a refresh   <span class="ok">merged</span>\n  An empty cart says so                <span class="ok">merged</span>\n  Pay with a card                      <span class="red">merge-conflict</span>  <span class="dim">both changed checkout.ts</span>\n  A mail after the payment             <span class="dim">blocked         waits for “Pay with a card”</span></p><p>  The run ended partial. Shall I repair “Pay with a card” and start the epoch again?</p>`;

  return {
    flow: { html: kit.drawing(`<div class="flow">${flow}</div>`, FLOW), width: 1080, height: 240, cut: '.flow' },
    talk: { html: kit.drawing(`<div class="term">${talk}</div>`, TALK), width: 840, height: 510, cut: '.term' },
  };
}
