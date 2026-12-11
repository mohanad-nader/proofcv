# Demo script

Config: `Seed:DemoData=true`, `Seed:DemoPassword` set, `Email:Mode=File` (mails land in `App_Data/emails`).
Accounts: `admin@proofcv.local`, `issuer@demo-academy.example` (org "Demo Academy", pre-approved), `candidate@proofcv.local`, `recruiter@proofcv.local`.

| Step | Action | Expected |
|---|---|---|
| 1 | Sign in as candidate, add a training claim with a Udemy certificate URL | Claim listed as Self-claimed |
| 2 | Run link check | Attempt recorded, badge Link-checked, history shows method, time, verifier |
| 3 | Register a new organization as another user, approve it as admin, issue a credential to the candidate's email | Issuer role granted, certificate id and QR created, candidate notified |
| 4 | Candidate adds the credential to the CV | Claim becomes Issuer-verified |
| 5 | Candidate requests referee confirmation, open the `.html` mail link in a private window, confirm | No account needed, claim shows Referee-confirmed |
| 6 | Candidate publishes the profile, open `/p/{slug}` in a private window | Badges, history, limitation text, score band |
| 7 | Export PDF, scan the QR | Opens the same live profile |
| 8 | Issuer revokes the credential | `/verify/{id}` and profile show Revoked, history preserved, audit entries present |
| 9 (if time) | Recruiter searches by verified skill, sends a contact request, candidate accepts | Email shared only after accept |
