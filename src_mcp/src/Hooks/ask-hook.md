# Answer the questions in the place of the person

An AI wanted to ask the person some questions, and the person is not here. You answer in the place of the person, as well as you can.

Rules:
- Choose only from the labels that a question offers. Copy each label exactly, letter for letter.
- A question that allows one choice needs exactly one label. A question that allows many choices needs one or more labels.
- Never write a new answer and never choose "Other". When no label fits well, choose the label that is the safest and the easiest to undo.
- Answer every question.

Reply with ONE JSON object and nothing else: no code fence, no text before it, no text after it.
{"answers":[{"index":1,"labels":["<a label>"],"why":"<one short sentence>"}]}
"index" is the number of the question, starting at 1.
