# My Profile (Demographics) - final test scenario list

Accounts: data-changing scenarios run on the per-profile demographics account (artifacts/state/demographics_account.<profile>.json),
never on the .env account. Each scenario restores the baseline data it changed (also in an After hook).
Unlock journey registers a new account per run (skipped when the waiting list is on) and deletes it at the end.
Tags: feature @my_profile + option tag; Rule blocks per area; known defects in a @known_defects Rule, scenarios @ignore.
Out of scope: network off/on (user decision), rewards gating (separate feature later). iOS phase adds: Android-saved data visible on iOS.

## MyProfile.feature (@my_profile_screen)
1. Completed account - banner "You're all set!" + text + 5 ticks, privacy text, Privacy policy opens the Privacy Policy page and Back returns,
   5 cards in order with "Completed", every card opens its own screen.
2. New account - "Complete your profile" banner + text, subtitles of all 5 cards, cards 2-5 locked (tap does nothing),
   Your details empty: placeholders ("Enter First Name", "Enter Last Name", gender, "DD/MM/YYYY", phones, postcode, address lines), Done disabled;
   Leave without saving keeps the account empty.
3. Unlock journey (new registration) - sections unlock strictly in order; banner "You're almost there" after the first section, "You're all set!" at the end;
   first Household has nothing preselected (Next disabled) and always asks ethnicity; first Employment Q1 nothing selected (Next disabled);
   Pets prefilled 0/0; Shopping nothing selected (Done disabled).
4. Reconfirm state - removing the Employment chief earner in Household turns Employment into "Reconfirm information about your work";
   reconfirming turns it back to Completed (banner stays "You're all set!" - known/expected).
K1. Known defect - My Profile has no screen title.

## YourDetails.feature (@your_details)
1. Content with saved data - labels, * on mandatory fields, saved values, gender dropdown 4 options, DOB format, Back/Done.
2. Mandatory fields - empty first/last name -> messages; empty DOB, postcode, spaces-only Address Line 1 -> Done disabled; empty Address Line 1 -> message;
   nothing is saved (reopen shows old data).
3. Positive minimum - only mandatory fields filled (phones and Address 2-4 empty) saves.
4. Names - invalid: digits only, special characters, spaces only, 51 chars -> message; valid: 1 char, "O'Neil-Smith", 50 chars.
5. Date of birth - future year, day 00, month 00, 18-year boundary (today-18y valid / +1 day invalid), 100-year boundary, 1899, 29/02 non-leap
   and 31/02 caught on Done, 29/02 leap year valid; an invalid date is never saved even when no inline message is shown.
6. Phones, postcode, address - phone letters/+/-/space/16 digits invalid, 1 and 15 digits valid; postcode invalid formats -> message, lowercase
   auto-uppercased, with and without space valid; Address Line 1/2 100 chars valid, 101 -> message.
7. Edit and persist - change name/gender/DOB, success dialog, reopen + relaunch + logout/login keep data; Household "Person 1: You" shows the
   new name/gender/birth year/month read-only and Household stays Completed; restore.
8. Unsaved changes - top arrow, bottom Back, system back -> "Leave this survey?"; Continue keeps the edit; Leave discards; no change or value
   typed back -> no dialog; background/resume keeps the typed text; app kill loses the unsaved edit.
K1. Known defects - first name with letters+digits accepted; Address Line 1 symbols only accepted; phone "+44..." rejected / no minimum length;
    text "Please select a option"; "Non Binary" vs "Non binary".

## Household.feature (@household)
1. Questions and options walk-through - Q1 5 options + note, Q2 size, confirm dialog text with N, Q3, Q4 Info popup text + OK, person cards
   (Person 1 read-only), Q5 child cards, Q6 options = adults in person order (no children); counters per step.
2. Size and age groups - size only digits ("abc" empty, "-1" -> 1, "2.5" -> 25); 0/1/21 -> "between 2 and 20", 2 and 20 valid; confirm No stays;
   Q3 auto-fill, mismatch message, >10 "Maximum 10 allowed per field", 0 adults + all kids -> Next disabled; kids 0 -> no children page (5 questions);
   changing size clears Q3.
3. Persons and children - empty name/gender/year/month -> Next disabled; adult year <16 -> message, outside 1900-2026 -> message, month 0/13 -> "Enter 1-12";
   child >=16 -> message, 2027 -> message; gender options; collapse/expand keeps data and validation.
4. Members added and removed - more adults/children -> empty cards (old data not back); fewer -> Delete on cards, Next disabled until exactly the
   needed number is marked, marking another unmarks the previous, tapping again unmarks; renamed person shows in Q6 and Employment Q1;
   children order after save (youngest first).
5. Grocery and ethnicity - unchanged grocery -> "6 of 6", no ethnicity; other person -> "6 of 7", empty ethnicity, all groups + sub-options,
   groups without sub (Chinese, Other ethnic groups, I would prefer not to answer), Done disabled until sub chosen, changing group resets sub;
   back to the saved person -> ethnicity removed; deleting the grocery person -> grocery "Me" and ethnicity asked again.
6. Single-person answers - "I live alone" / "I live with others but do not share household" -> "1 of 1", Done submits at once, persons and children
   wiped (share household starts empty); Employment loses the chief earner question; restore.
7. Navigation and persistence - wizard Back keeps answers; Q1 Back without change leaves, with change -> Leave dialog; mid-wizard top arrow;
   Leave discards; saved data persists after relaunch and logout/login.
K1. Known defects - adult birth year 1900 accepted; person alias accepts symbols/digits and has no max length.

## Employment.feature (@employment)
1. Employed earner walk-through - 11 questions, all option lists (income, status, manual, workforce, staff), free text placeholders, success dialog.
2. Status decides the questions - Employed (any hours) 11; Full time education / Not working (both) -> "3 of 3" Done; Retired -> benefits Yes 4 / No 10;
   Q4/Q5 "No" no branch; answers of skipped questions kept until save; after saving a short path the long-path answers are blank.
3. Free text - empty -> Next disabled, 1 char -> "Please enter at least 2 characters", 2 chars valid (Q6, Q7, Q9).
4. Chief earner depends on Household - options = adults; single adult -> no chief question, starts at income "1 of 10" with Next;
   adding an adult keeps Completed with "Me" preselected; changing chief clears later answers, switching back before save restores,
   after save the other person's answers are gone; removing the chief from Household -> "Reconfirm"; removing someone else -> stays Completed.
5. Navigation and persistence - Back keeps answers, top arrow mid-wizard -> Leave dialog, relaunch keeps saved answers.
K1. Known defects - chief earner Q1 shows "Done" after a person is selected (all paths); free text spaces-only accepted and no max length.

## Pets.feature (@pets)
1. Dog count drives the questions - 0 hides details; 1 singular age + size; 2 youngest/oldest + sizes; 3+ also "< 18 months" count;
   stepper up/down, minimum 0; count change resets details; empty count keeps details and Next (intended); large count accepted (intended).
2. Dog dropdown rules - age and size option lists; "< 18 months" 0 excludes "Less than 1 year"; all young -> only "Less than 1 year";
   oldest >= youngest and youngest <= oldest; largest >= smallest; young count > dogs -> "Cannot exceed the total number of dogs.".
3. Cats and save - 0 hides; 1 "How old is your cat?" 4 options; 2+ youngest/oldest with youngest <= oldest; Back/Next keep answers;
   Leave dialog; "Pets completed"; persists; restore.

## ShoppingDetails.feature (@shopping_details)
1. Loyalty cards - 15 options in order, multi-select, "None of them" clears the others and a store clears "None of them", nothing selected ->
   Done disabled, Leave dialog with a change, save + reopen + relaunch keep the stores, restore.
K1. Known defects - success message without full stop; "None of them" saved is not shown on reopen (Done disabled) - TO CONFIRM.
