# Roles of your own: reviewing something that is not code

## whatItIs

A review role is a reviewer with one question. This product ships five — plan critique, conventions, architecture, security and reliability, performance and UX-DX — and **the roles you add are your own**, with names in your own language and the questions you want asked.

The gate does not change around them. The same rounds, the same threshold, the same findings with the same categories, the same verdict. What changes is what a reviewer is asked, and that is the prompt you write.

## why

The five that ship are the five a programmer wants. Somebody checking requirements against a specification, reading a set of candidate CVs, or going over a product description before it is published wants a different question — and nobody can think of every one of them in advance, which is why it is a list you edit rather than a list we ship.

## setup

The roles are edited in **Reviews › Roles & prompts**; **Edit roles…**, under the stages in **Reviews › Stages**, jumps there. Press **Add a role**, under the code stage, give it a name, and write its general prompt — the question it asks when nobody has chosen otherwise. Add more prompts for narrower questions; a role asks its general prompt, and the other prompts are texts you can read and rewrite.

The five shipped roles are in the same place. You can rewrite the text of any of their prompts and add prompts of your own to them; you cannot rename them, move them to the other stage, or delete what they ship with, because their names key settings you already have, sessions that are open, and every round already recorded — and the review server reads none of those from your configuration, so a place that let you change them would be showing you something no round would ever do.

**An id is generated for you** and shown under the name. It is what the setting, the session file and the database call your role, so it never changes afterwards — rename the role as often as you like.

**At most five roles are active per stage.** A sixth cannot be ticked; switch one off first. A role you add arrives switched off — it has no question yet — and switching it on is refused while five are already active, so what Roles & prompts shows is what will run. A role that is switched off stays in Roles & prompts with everything you wrote in it.

## usage

Everything in Roles & prompts saves itself a moment after you stop typing. The prompt TEXT is written to a file beside your other coai data, which is where the server has always read prompt overrides from — so a prompt you rewrite survives an update, and deleting the file restores what this product ships.

**A role for something that is not a programming task** is run by `review_document`, the document gate, when its stage is *Code review*: it reads a DOCUMENT instead of a diff, and Roles & prompts files it under **Document stage**. On the plan or the feature stage such a role is kept and takes part in no round — there is no plan gate for work that is not programming, and a feature review reads code. Roles & prompts says so on the role.

**Roles & prompts, control by control.** Four headed groups — **Plan stage**, **Code stage**, **Document stage** and **Feature stage** — one per kind of round, and each role sits in the one its stage and its kind put it in. A role opens into its **Name**, a **Stage** picker (Plan review, Code review or Feature review), **A programming task** and **Active**. *Active* is the role's ONE switch: unticked, it takes part in no round, and its box in **Reviews › Stages** says where the switch is. Under them every prompt is a row of three: what the picker shows, the picker's tooltip, and the text. On a shipped prompt the first two are fixed and **Restore** takes your text away again; on a prompt of your own all three are yours and **Remove** takes it off. **Add a prompt** adds one to that role, and **Remove this role** — offered only on a role of your own — takes the role away.

**Removing a role asks first**, and takes the prompts you wrote in it away with the role — the row can be typed again, the paragraphs under it cannot.

**A deletion the server has not been told about yet is listed at the top of Roles & prompts**, with the reason, and its prompts are kept until the server has it. **Reload Window** is offered when the reason is that this window's settings mirror stood down — a newer build owns the settings file, and reloading is how this window becomes that build. **Finish the deletion anyway** deletes the prompts now, and says what that costs before you press it: the server may go on running the role without its text until its settings catch up, and rounds against it will complain each time.

## whatCanGoWrong

**A `coai-mcp` older than 0.19.0 never reads your roles.** It is the release that learned to: below it, the roles are in the panel and in no round — nothing fails and nothing says so, which is why Roles & prompts shows a warning naming the version you have. Update the server in **Setup › MCP server**.

**A Team server runs the roles its operator configured.** It ships with the same five and its operator can add more — `Coai:ExtraRoles` on the server, or `Coai:AllowAnyRole` to accept any VALID role id, whoever named it. The panel asks each configured server which roles it runs and says so beside the role, BEFORE a round rather than in its result: *work runs Architecture, Conventions — not Requirements we wrote*. A server too old to be asked, or one that could not be reached, still runs the five that ship — and the sentence tells you which of those two happened, because one is fixed by upgrading a server and the other by looking at a network.

**Two sides, two sets of roles.** With *This side* on, your roles belong to the side you are on, like your rounds and thresholds. The prompt files do not: a question you wrote is one question, wherever you ask it.
