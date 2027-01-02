<!-- words: gear, sidebar, panel, menu, tabs, sections, text size, zoom, tone, contrast, font, bigger text, settings page, place -->
# The sidebar and the Settings page

## whatItIs

The sidebar shows what you look at every day. The Settings page holds everything you set up once.

![sidebar] The sidebar: five sections. A press on a heading opens it.

The sidebar has five sections: **Notifications**, **Design gates**, **Architecture gates**, **Phrases** and **Bugz**. Below it stands a second view, **Saved sessions**.

The Settings page has seven tabs:

- **Models**: every model that coai may use, each on its own card.
- **Reviews**: the review gate, in four parts: **Stages**, **Roles & prompts**, **The gate** and **Limits**.
- **Cons & consask**: who gives advice, in two parts: **Cons** and **Consask**.
- **Chat**: the model and the prompts of a chat.
- **Setup**: **Vendor keys**, **Team servers**, **MCP server**, **This side** and **Role models**.
- **Prompts & Commands**: every text that coai sends to a model.
- **Plans**: the work plans of the open folders.

## why

You need a few things all the time and the rest almost never. So the sidebar stays short, and a choice that you make once has a page with room for its explanation.

## setup

Nothing. Both are there when the extension is installed.

## usage

**Open the Settings page.** Move the mouse over the sidebar and press the gear in its title bar. Or run **ConnectOtherAIs: Settings** from the command palette. There is one Settings page per window: a second press shows the same page again, at the place where you left it.

![settings-page] The Settings page at Reviews, Limits. The tabs are on top, the parts of a tab below them, the buttons for the text beside the title.

**Change something.** There is no Save button for a setting: it is saved as you change it. Two things are different: a prompt text has its own **Save**, and a button that deletes something asks first.

**Find out what a setting does.** Hold the mouse over the small **?** beside it. To find a word on the place you see, press `Ctrl+F`.

**Use the keyboard.** In a row of tabs, the left and right arrows move to the next tab, and Home and End go to the first and the last.

**Change the text.** Beside the title are two pairs of buttons, **−** and **+**. The pair with the magnifier changes the size, the pair with the sun changes the tone: brighter, or dimmer and warmer. Each goes five steps in both directions. They change every page of coai at once. The values are the settings `coai.uiScale` and `coai.textTone`; zero is the look of your theme.

## whatCanGoWrong

**The gear is not there.** VS Code hides the buttons of a view until the mouse is over it. The command works always.

**A tab has a red mark with a number.** A folder or a path in it was not found. Open the tab: the same mark stands at the line that has the problem.

**The page is gone after a window reload.** Press the gear again. It opens on **Models**, because the place is remembered only while the window lives.

**A change does nothing.** A round that is already running keeps the old value; the next one takes the new one. If it still has no effect, look whether the same value stands in the `coai` entry of your AI client: that one wins over the page.
