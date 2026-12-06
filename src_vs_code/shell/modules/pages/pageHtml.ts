// The html of a page (v2 epoch 4 E4 s1 t2). One script and two stylesheets, each by the page's nonce, and a content policy that allows exactly those and nothing else:
// no inline style, no inline handler, no image, no frame, no connection, no other origin. A page's text is set by its script with `textContent`, never as html.
import { escapeHtml } from '../../../src/webviewHtml';

export interface PageHtmlOptions {
  /** The page: its id is the `data-page` of the body (the script reads it to keep its state), its title is the document's. */
  readonly page: { readonly id: string; readonly title: string };
  /** Base64url, from `webviewNonce()`; it is escaped like every other text, so a value with a quote could not leave its attribute. */
  readonly nonce: string;
  /** The webview addresses of the page's script (`dist/pages/<id>.js`) and of the kit's and the extension's stylesheets. */
  readonly script: string;
  readonly kitStyles: string;
  readonly pageStyles: string;
}

/** The whole document. */
export function pageHtml(options: PageHtmlOptions): string {
  const nonce = escapeHtml(options.nonce);
  const policy = `default-src 'none'; script-src 'nonce-${nonce}'; style-src 'nonce-${nonce}'`;

  return `<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="UTF-8">
<meta http-equiv="Content-Security-Policy" content="${policy}">
<meta name="viewport" content="width=device-width, initial-scale=1.0">
<title>${escapeHtml(options.page.title)}</title>
<link rel="stylesheet" nonce="${nonce}" href="${escapeHtml(options.kitStyles)}">
<link rel="stylesheet" nonce="${nonce}" href="${escapeHtml(options.pageStyles)}">
</head>
<body data-page="${escapeHtml(options.page.id)}">
<div id="root"></div>
<script nonce="${nonce}" src="${escapeHtml(options.script)}"></script>
</body>
</html>
`;
}
