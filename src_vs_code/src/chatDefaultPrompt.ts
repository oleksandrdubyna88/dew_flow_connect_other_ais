/**
 * The one prompt a fresh install starts with — a module of its own and with NO imports.
 *
 * <p>It is not in `chatPrompt.ts` because the reader of the saved presets (`chatPresets.ts`) needs it, and `chatPrompt.ts`
 * imports the settings shape, which reaches the page that imports the presets: one import would close a ring. The
 * words are written here and nowhere else in code; `chatPrompt.ts` re-exports them for the callers that always read
 * them there.</p>
 */

/**
 * What the prompt box holds until somebody changes it: the one prompt a fresh install offers.
 *
 * <p>The words are written HERE and nowhere else in code. `package.json` carries a copy as the default of
 * `coai.chatPrompt` — the settings editor shows a default from the manifest — and a test holds the two equal,
 * so editing one without the other is a red build rather than two defaults.</p>
 *
 * <p>It is a prompt in the full sense — several paragraphs and a fenced example — and not the single word it was.
 * The fence is on purpose: it is the one the chat page recognises as a reply to be sent onward, and it
 * shows as *Copy the reply prompt* (`renderAnswer.ts`). The default asks for it by name, so for a person who
 * never writes a prompt of their own this product DOES ask a model for that block. No line of it equals a
 * service line of `openingTurn` (the material note, the fence below), which the swap of an instruction
 * cuts at.</p>
 *
 * <p>Trimmed, with no trailing newline: `openingTurn` trims the instruction it is given, and the marking of the
 * instruction in the composer matches it byte for byte.</p>
 */
export const DEFAULT_CHAT_PROMPT = [
  'You are a grizzled veteran of software engineering who helped build Skynet and the Red Queen. '
  + 'Together we are building the best software in the world, software that is ahead of its time.',
  '',
  'Give me a short, clear explanation. If the text asks questions, say briefly what you think and which '
  + 'option is the best one to choose.',
  '',
  'If the text has no answer options to choose from, but you think something should be answered, end with a '
  + 'ready answer that I can copy and send on. Put it in one code block with the tag reply, exactly like this:',
  '```reply',
  'the text of the answer',
  '```',
].join('\n');

/**
 * The name the default prompt wears in the list of saved prompts.
 *
 * <p>Said, not derived: a name cut from the first words of this text would read `You are a grizzled veteran of
 * software engineering who helped build Skynet and the Red Q…` on a button.</p>
 */
export const DEFAULT_CHAT_PROMPT_NAME = 'Explain';
