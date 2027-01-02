/**
 * The made-up world of the help's pictures (issue #1275): every person, folder, host, repository and time in a picture
 * comes from here or from the `pictures.mjs` of an article, never from a real PC. `help-leaks.mjs` refuses anything else.
 */
export const NOW = Date.UTC(2027, 0, 14, 10, 30);
export const PERSON = { user: 'alex', host: 'dev-box', home: '/home/alex' };

/** So many minutes before the made-up now, as the product stores a time. */
export const ago = (minutes) => new Date(NOW - minutes * 60_000).toISOString();

export const REPOS = { shop: '/home/alex/work/demo-shop', api: '/home/alex/work/demo-api', docs: 'C:\\Users\\alex\\work\\demo-docs' };
export const BRANCHES = { cart: 'feat/cart-total', login: 'fix/login-again', docs: 'docs/first-steps' };
export const HOSTS = { build: 'build.example.com', test: 'test.example.com' };
export const SESSIONS = ['shop-cart', 'shop-login', 'api-orders'];
export const CONVENTIONS = 'https://git.example.com/team/conventions';
