# Agent B: what was built

- `ClaimStatusResolver` and `TrustScoreCalculator` are the exact pure functions from 8.4, covered by 19 + 10 table tests.
- `VerificationRecorder` is the only writer of `VerificationAttempt` and of `Claim.Status/CurrentLevel/VerifiedAt/ExpiresAt`.
- Verification is append-only. Revocation and expiry append superseding rows; nothing is updated except `Pending -> terminal` once.
- Editing a claim's identifying fields (title, organisation, dates, `handle/repoUrl/certificateUrl/courseUrl/url`) closes pending checks and supersedes active successes (decision 7).
- Public reads go through `ClaimPublicQuery` only: no referee names/emails, no file URLs, no error text.
- Tokens: `Email` and `Referee` hash tokens with `ITokenService`; GET pages never consume; POST consumes with a conditional `UPDATE`.
