/** A conversation in which an AI passes the plan gate — drawn, because the AI's own window is not coai's. */
export async function pictures(kit) {
  const call = (name, what, answer) => `<div class="call"><span class="dot">●</span> <b>coai</b> · ${name} <i>${kit.escaped(what)}</i></div><div class="answer">└ ${kit.escaped(answer)}</div>`;

  return {
    talk: {
      html: kit.drawing(`<div class="you">&gt; Show the total in the cart</div>
<p>I write the plan first, then I let coai review it.</p>
${call('open', 'demo-shop, feat/cart-total', 'session opened, stage: plan')}
${call('review_plan', 'plan: show the total in the cart', 'verdict: revise · 2 of 2 reviewers answered · 2 findings')}
<p>The first finding is right: the plan does not say what an empty cart shows. The second is wrong: prices are already rounded.</p>
${call('resolve', '0: accept · 1: reject, “prices are rounded in the order”', 'recorded, the next round may start')}
${call('review_plan', 'the corrected plan', 'verdict: proceed · 2 of 2 reviewers answered · 0 findings')}
${call('resolve', 'no findings', 'plan stage passed')}
<p>The plan is accepted. Now I write the code.</p>`,
        `body { font-family: var(--vscode-editor-font-family, monospace); line-height: 1.6; } p { margin: 10px 0; } .you { background: #2d2d2d; padding: 4px 8px; margin-bottom: 10px; }
         .call .dot { color: #3fb950; } .call i { color: #9d9d9d; font-style: normal; } .answer { color: #9d9d9d; margin: 0 0 8px 12px; }`),
      width: 760, height: 480,
    },
  };
}
