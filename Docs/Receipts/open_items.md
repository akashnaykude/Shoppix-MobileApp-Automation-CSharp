# Receipts - open items (status 19/12/2026)

Done: Receipt history + Receipt upload automated and green on all 3 targets (Android local rc_and_f5 13/13,
iOS BrowserStack rc_ios_s7 11/11, Android BrowserStack rc_abs_s6 11/11). Reports in
`<repo parent>\Reports\19-Dec-2026\Regression\...\ReceiptHistory+ReceiptUpload_*`. Nothing committed yet.

## Waiting for the user's answers

1. iOS search "tes"/"TESCO" listed Neonmart rows in 2 of 3 runs (Android lists only Tesco): defect? Retest on Monday.
2. iOS differences: no Snap again on rejected details; filters/search kept across tabs; search kept after opening a
   receipt; digital receipts offer other challenge reasons. Defect or by design?
3. "Don't forget!" -> "No, go back" deletes all taken photos without a warning (Back arrow warns): defect?
4. Camera permission "Deny & don't ask again": Receipt tab shows only a toast, no route to Settings; Gallery is inside
   the scanner so it is blocked too: defect?
5. Android local History 5.3-5.9 min (2 logins incl. the empty account): accept, or run the empty-account check apart?
6. Paper/camera snap tests stay Android local only (BrowserStack phones stand upright -> tilt message), or try an
   emulator with flat sensor values?
7. Commit/push?

## Next steps after the answers

- Move confirmed defects to a defect sheet (`Tools\Defects\...`), keep by-design items out; update the feature files'
  known defects rules and `.github/copilot-instructions.md` (Receipts section).
- Faster CountRows (big drags) so upload time does not grow with today's pending receipts.
- Run the `@ats` email-forward test on a weekday 9:00-21:00 IST.
- Add a receipts sanity step (`Features\Sanity\coverage.json`).
