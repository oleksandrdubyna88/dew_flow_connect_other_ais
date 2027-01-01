Draw the variants for the coai gate that is open on this branch: the design gate (UI) or the architecture gate. A person
will look at Today and your variants side by side and choose one before any code is written. Use your design skill or
mode when you have one.

Write ONE JSON file (at most 1 MiB) in the shape of `shared/gate-variants.schema.json` of coai. Keep it out of your
commits: pass it to `review_variants`, fix what you accept after `resolve`, then pass the final file to `show_variants`.

**Content**

- `today` shows the product as it is now (or `newPage: true` / `newSystem: true` when nothing exists yet). Then 2 or 3
  variants, ids `v1`, `v2`, `v3` in this order.
- Variants must be really different: another order, another place, another way of working, another split into parts.
  Another colour or other words is not a variant.
- Take colours, words, controls and names from the real code. Block names in a diagram are the real names in the code.
- All data in a mockup is made up: no real names, e-mails, keys or secrets.
- When the person asked for new drawings ("Neither"), their note says what must change: answer it.

**Text** — the reader may not be a native speaker of the language you write in.

- Write in the language that the gate's opening message names ("The person reads the gate in …"; `status` repeats it). When
  it names no language, write in English. Words inside a mockup and names in a diagram stay as the product has them.
  `effort` (small, medium, large) and `risk` (low, medium, high) are always these English words: the page translates them.
- Short sentences (at most 25 words), common words, one idea per sentence.
- `problem` comes first on the page: one to three sentences on what is wrong or missing today and whom it troubles. Write
  it for a person who has not read the plan. It is not the solution: that is `whatChanges`.
- Fill every text field: `problem`, `whatChanges`, `how`, `affects`, each variant's `name`, `summary`, `good`, `bad`,
  `effort`, `risk`, the `comparison` (`difference`, `better`, `worse`, `tradeOffs`, `why`) and the `recommendation`.

**Marks** — every change is marked, or the person cannot see it.

- Design: an element that is new, changed or removed carries `data-change="added" | "changed" | "removed"`, and may
  carry `data-note="<one short sentence>"`, shown on hover. A removed element appears in Today with
  `data-change="removed"`.
- Architecture: each block is `<g data-block="<id>" data-change="added|removed|changed|same" data-explain="<what it is
  and what it is for>">`; each arrow `<g data-flow data-change="..." data-explain="...">`. Every block needs
  `data-explain` — a block without one is refused.

**Markup**

- Design screens are `{name, markup, css}`. `markup` is an XHTML fragment and must be well-formed XML: close every
  element, quote every attribute, write `<br/>`, escape `&` as `&amp;`. A refusal names the line and the column.
- Interaction is declarative only: `data-goto="<screen name>"` switches the screen, `data-toggle="<element id>"` shows or
  hides an element; `<details>`, `<input>`, `<select>`, `<textarea>` and CSS `:hover` work. No JavaScript, no forms that
  send, no links out, no outside images (a `data:image/png|jpeg|webp` image is fine), no `@import`, no `url(` except a
  data image or `#id`, no backslash in CSS.
- An architecture diagram is one `<svg>` with a `viewBox`, well-formed XML. No `foreignObject`, no animation, no links.
