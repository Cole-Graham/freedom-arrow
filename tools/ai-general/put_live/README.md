# put_live: a new server side of the general goes live

`put_live.sh DIR HASH EXPECT [FILES] [NUMBERS]` puts the bridge of DIR, its FILES and its NUMBERS into the live folder together, at the first moment no match has asked for 60 s, and takes all of it back together when the new one does not come up. Only after TARS's PASS on the folder.

- It runs from `/home/sam/linuxai/scratch/ba-types` on the deck (with `bridge_put.py` beside it). This folder is the kept copy. Nobody writes files into the live folder without it; numbers in `tune.json` may be set by hand.
- Exit 0 is the only success. 1: nothing live. 2: the old one is back. 3: a person looks. 130: cancelled.
- "changed since the check was made": another swap came first. Call it again.

Tests, on a copy of the live folder, without touching the service:

    for t in test more four five six; do BEFORE_COPY=<copy of the folder before the change> python3 swaptest/$t.py <folder with the change>; done

The same bridge with other files beside it, a question in the model, a match in its setup and one that begins while the files go in (1 January 2027, TARS #898):

    python3 asked_test.py bridge_put.py

The change they know is the one of 31 December (bridge, income.py, aa-reach.json, five lessons). The folder must be called `swaptest`: the stand-in for the service refuses to run anywhere else.
