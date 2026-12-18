# Restriction levels (home page redesign)

## Why
The administrator home page mixes two opposite rules (checked = allowed above, switch on = blocked below) and is long. Picking "how restricted should this account be" should be one decision.

## Approaches
1. **Level first, details on demand** (chosen): fastest to understand; needs the levels to be defined.
2. Three tabs with one rule ("on = can use"): less scrolling, still many decisions.
3. One list with Allowed/Blocked buttons: smallest change, smallest gain.

## Home page
Protection card, account picker, then:
- Four choices: **Open**, **Repair shop**, **Strict**, **Custom**.
- A plain summary of the chosen account: what it can use and what it cannot.
- "Change details" opens today's controls, every row reading the same way: on = the account can use it.
- Pending changes are applied with the existing Apply bar.

## Levels (proposal)
| | Open | Repair shop | Strict |
|---|---|---|---|
| USB storage, CD/DVD, phones, printers | usable | blocked | blocked |
| Network, Bluetooth | usable | blocked | blocked |
| Camera, microphone, screenshots | usable | blocked | blocked |
| Speakers | usable | usable | blocked |
| Command line and system tools | usable | blocked | blocked |
| Folders | all | Desktop | Desktop |
| Programs | all | all | only the chosen ones |

Choosing Strict opens the program picker. A profile that matches no level is shown as Custom, so nothing new is stored and existing settings stay as they are.

## Not included
Editing or adding levels, changes to what is enforced.
