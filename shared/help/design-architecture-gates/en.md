<!-- words: variants, mockup, drawing, screenshot, UI change, architecture change, neither, redraw, choose, diagram, gate file, note -->
# Design and architecture gates

## whatItIs

At these two gates your AI draws two or three variants of a change before it writes the code, and you pick one. The design gate shows screens. The architecture gate shows diagrams of the parts and how they are connected.

Both gates are between the plan and the code. If a change needs both, the architecture comes first. No code is reviewed until a variant is chosen.

## why

A plan in words does not show what a screen will look like. When you see the drawings side by side you can choose in a minute. To change finished code takes much longer.

## setup

The gates open by themselves. Each plan must say in two lines if it changes what people see and if it changes the structure:

- `UI change: yes` or `no`, and a short reason
- `Architecture change: yes` or `no`, and a short reason

A plan without these lines is refused. The instructions that coai gives your AI tell it to write them.

To change how the gates work, open **Settings**, then **Reviews**, then **Stages**, and find **Design and architecture gates**.

![settings] The settings of both gates

- **Design gate** and **Architecture gate**: with **Wait for me** you choose. With **Let the models pick** the models that are ticked for **reviews plans** choose. This needs at least two models, and all of them must pick the same variant. In every other case you choose.
- **Language of the gate texts**: the language of the buttons and of the explanations. Words inside a drawing stay as they are in your product. The explanations of a file that is drawn already keep their language.
- **Texts when a gate opens**: **Hidden** shows only the drawing. **Narrow** and **Wide** show the explanations beside it.
- **Screens of a drawing**: **A list** or **Buttons**, for a drawing with more than one screen. The gear on the page of a gate changes this setting and the one before it.
- **Rounds** and **Passes at or under** are the two numbers for the review of the drawings.

## usage

Your AI draws the variants, and the models that are ticked for **reviews plans** review the drawings. Then it asks for advice once more, with `cons`. After that the file appears in the sidebar, in the section **Design gates** or **Architecture gates**. Its row names the repository and the branch. The name of the terminal session that asks stands above it. If no file is there, press ⟳ to look again.

![sidebar] Two files wait for a choice, each from a session of its own

**To choose a variant:**

- Press **Open**. The drawing opens in a page of VS Code. After an update of coai-mcp, a file that still waits for you opens with the new look. Its drawings and texts stay the same.
- Look at the variants with the tabs **1**, **2** and, if there is a third one, **3**. **Today** shows how it is now, unless the thing is new. **Compare** puts two side by side, **All** shows every one.
- Press the button of the variant that you want, in the row at the top. Nothing is chosen before you press it.
- Press **Send**. Your AI goes on with that variant.

![choose] Variant 1, then variant 2, then the press on variant 1, and the page after Send

If you like none of them, press **Neither** and write in the note what has to be different. Your AI then draws a new file.

**What the page shows.** **Marks** colours what is added, changed and removed. **Narrow** and **Wide** open the texts: the problem, each variant with its good and bad sides, the effort and the risk. There one variant is marked **Recommended**. With **Interact** you can press the buttons inside a drawing. With **Move** you drag the drawing. The zoom changes all drawings together. The two small buttons at the right end save a copy of the page and show it on the full screen. If a model that gives advice did not answer, the page says which one and why.

![texts] The drawing with its explanations at the right

**To say more with your choice,** press **Add a note**. The note opens at the right. You can also show what you mean:

- Copy a screenshot, and press **Ctrl+V** on the page.
- The picture appears in the note. Write under it what is meant.
- Press the picture to see it large. Press ✕ to take it away. Its words then move up into the note.

![screenshot] A note, the pasted screenshot, the words under it, and the screenshot shown large

A note takes up to 5 pictures, each up to 5 MB, and 12 MB together. They can be PNG, JPEG, GIF or WebP. Your AI gets the words and the pictures. The reviewers of the code get your note too, but not the pictures.

**To talk about the drawings first,** press the button that begins with **Go to**. It copies the number of the file and opens the terminal of the AI that asks. Paste the number there and write your question.

**Later** you find decided files in **Show review rounds**, on the tab **Gates**. It says what was chosen, when and by whom. Press a title to see all variants that were offered and your note. The manual tests that you sent are on the same tab.

Your AI uses three server tools for this: `review_variants` for the review of the drawings, `show_variants` to show them to you, and `variant_choice` to wait for your answer.

## whatCanGoWrong

- **The plan is refused.** One of the two lines is missing, stands there twice, or has a reason of fewer than three words. Your AI has to repair it.
- **Send stays grey.** No variant is pressed yet, or a picture is still being read.
- **“Neither” needs a note.** Write in the note, or under a picture, what has to change.
- **Your AI does not go on after you chose.** It may have ended its turn while it waited. Write to it that you have chosen.
- **The button says “Terminal not known”.** The session was closed or is on another PC. The choice still works.
- **Update coai-mcp to see gate files.** The installed server is too old. Update it in **Settings**, **Setup**, **MCP server**.
- **A picture cannot be added.** Programs that copy text and a picture together paste only the text. Take a screenshot instead. An old coai-mcp, and a server that is reached only through CredsForDevs, take words and no pictures.
- **You closed the page before Send.** The note and the pictures that were not sent are lost. Add them again.
