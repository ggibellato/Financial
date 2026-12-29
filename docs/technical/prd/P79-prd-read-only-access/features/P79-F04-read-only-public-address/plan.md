# Implementation Plan: Read-Only Public Address

**Prerequisites:**
- P79 F01, F02 and F03 merged.
- One stage, one PR.
- Only test data, on a local port. Nothing changes in the installed app.
- No comments in any code.

### Stage 1: Switch, rule and label

**1. The switch** - Read the optional switch from the access file. A value that isn't true or false makes the file unusable (spec §3, §6).

**2. The rule** - Read the address from the header, add the second reason to the person, and refuse with its own code and message (spec §2, §5).

**3. API tests** - Prove the refusal at every address, both addresses, the odd headers, a switch changed while running, and reads that change nothing (spec §7).

**4. The screens** - Keep the reason from the access answer, and show it in the label and on the page made for changing data. Place the longer label on a phone (spec §3, §5).

**5. Documents** - Describe the header, the switch and the code, and name them in the remote access plan (spec §4).

**6. PRD boxes** - Tick the F04 criteria, CF-03 and CF-04 in their own commit.
