<!-- words: gear, sidebar, panel, menu, tabs, sections, text size, zoom, tone, contrast, font, bigger text, settings page, place -->
# The sidebar and the Settings page

## whatItIs

The sidebar shows what you look at every day. The Settings page holds everything you set up once.

![sidebar] The sidebar: six sections. A press on a heading opens it.

The sidebar has six sections: **Notifications**, **Design gates**, **Architecture gates**, **Manual tests**, **Phrases** and **Bugz**. Below it stands a second view, **Saved sessions**.

The Settings page has seven tabs:

- **Models**: every model that coai may use, each on its own card.
- **Reviews**: the review gate, in four parts: **Stages**, **Roles & prompts**, **The gate** and **Limits**.
- **Cons & consask**: who gives advice, in two parts: **Cons** and **Consask**.
- **Chat**: the model and the prompts of a chat.
- **Setup**: **Vendor keys**, **Team servers**, **MCP server**, **This side** and **Role models**.
- **Prompts & Commands**: the texts that coai sends to other models, and the ones it gives to your own AI.
- **Plans**: the work plans of the open folders.

## why

You need a few things all the time and the rest almost never. So the sidebar stays short, and a choice that you make once has a page with room for its explanation.

## setup

Nothing. Both are there when the extension is installed.

## usage

**Open the Settings page.** Move the mouse over the sidebar and press the gear in its title bar. Or run **ConnectOtherAIs: Settings** from the command palette. There is one Settings page per window: a second press shows the same page again, at the place where you left it. This is also so after you closed it.

![settings-page] The Settings page at Reviews, Limits. The tabs are on top, the parts of a tab below them, the buttons for the text beside the title.

**Change something.** Most settings are saved as you change them. Two places have a button: **Save** for a text on **Prompts & Commands**, and **Save price** for the price of a subscription. Take care with a button that removes something: not every one asks first.

**Find out what a setting does.** Hold the mouse over the small **?** beside it. To find a word on the page that you see, press `Ctrl+F` (`Cmd+F` on a Mac).

**Use the keyboard.** In a row of tabs, the left and right arrows move to the next tab, and Home and End go to the first and the last.

**Change the text.** Beside the title are two pairs of buttons, **−** and **+**. The pair with the magnifier changes the size, the pair with the sun changes how strong the text stands out. Each goes five steps in both directions. They change every page of coai at once, but not the sidebar. The values are the settings `coai.uiScale` and `coai.textTone`; zero is the normal look.

## whatCanGoWrong

**The gear is not there.** VS Code hides the buttons of a view until the mouse is over it. The command works always.

**A tab has a red mark with a number.** A folder or a path in it was not found. Open the tab: the line with the problem is red too, and says what is missing.

**The page is gone after a window reload.** Press the gear again. It opens on **Models**, because the place is remembered only while the window lives.

**A change does nothing.** A round that is already running keeps the old value; the next one takes the new one. If it still has no effect, look at the `coai` entry in the settings of your AI client: a value that stands there wins over the page.
