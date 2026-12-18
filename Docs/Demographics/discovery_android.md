# My Profile (Demographics) discovery - Android local 7342ffa0, build 13.0.0 (1796633504), stage, .env account

Raw captures: artifacts\discovery\dp\ (d*/y*/h*/e*/p*/s* xml+png)

## Original data of the .env account (restore target)
- Your details: Akash / Naykude / Male / 01/01/1994 / home phone empty / mobile empty / Postcode E16AN / Addr1 Nautilus House / Addr2 8A Brushfield Street / Addr3 empty / Addr4 London
- Household: Q1 "Share household with a partner or family members"; Q2 size 4; Q3 adults 3, under-16 1;
  Q4 Person1 You: Akash Male 1994/1; Person2 Dad Male 1958/1; Person3 Wife Female 2003/1;
  Q5 Child1 Riya Female 2023/1; Q6 grocery = Me
- Household person order: Person 2 = Dad, Person 3 = Wife (Q6 / Employment Q1 options follow this order: Me, Dad, Wife)
- Employment: Q1 Me; Q2 "£0 - £9,999"; Q3 "Employed - over 30 hours a week"; Q4 Yes; Q5 Yes; Q6 "BE Comp";
  Q7 "Information Technology & Software"; Q8 Manual; Q9 "BE"; Q10 "1 - 24"; Q11 "1 - 4"
- Pets: Q1 dogs 4; < 18 months 2; youngest "Less than 1 year"; oldest "From 4 to 7 years"; smallest "Small – 5 to 10.9 kgs";
  largest "Very Large – Over 45 kgs". Q2 cats 4; youngest "From 4 to 7 years"; oldest "From 4 to 7 years"
- Shopping details: Tesco, Morrisons, M&S
- All of the above verified restored at the end of discovery (13:40).

## My Profile screen
- No title (only "Back") - same as menu-page title issue.
- Banner "You're all set!" + 5 step ticks; privacy text + "Privacy policy" link; 5 cards each with "Completed".
- Cards are not clickable in a11y tree (tap the title text). Needs scroll for Pets/Shopping details.

## Your details (single form, Back / Done)
- Fields: First Name*, Last Name*, Gender* (inline dropdown: Male, Female, Non Binary, Prefer not to say), Date of Birth* (DD/MM/YYYY masked numeric text),
  Phone (Home), Phone (Mobile), Postcode*, Address Line 1*, Address Line 2, 3, 4.
- Names: empty/spaces/digits-only/special -> "Please enter a valid first name" / "...last name". Letters+digits ("Ak1sh") ACCEPTED (ask user). "A", "O'Neil-Smith" ok.
- DOB inline: future -> "Please enter a valid year"; 00 -> "Day must be between 01 and 31"; month 00 -> "Month must be between 01 and 12";
  < 18 -> "You must be at least 18 years old" (09/12/2008 ok, 10/12/2008 not, today 09/12/2026); > 100 years -> "Please enter a valid date of birth"
  (31/12/1925 saved OK, 09/12/1925 rejected); 1899 -> "valid year". On Done: "February doesn't have 29 days" / "...31 days".
  Inline check is inconsistent (31/12/2025 no inline error, caught on Done).
- Empty or partial DOB / empty postcode / spaces-only Addr1 -> Done disabled (no message). Empty Addr1 -> "Please enter a valid address".
- Phones: digits only, 1..15 digits; "+", "-", spaces, letters, 16+ digits -> "Please enter a valid phone number". No min length ("123" ok).
- Postcode: UK format, lowercase auto-uppercased; invalid -> "Please enter a valid UK postcode".
- Address lines: no format check ("@@@" enables Done).
- Done (valid) -> dialog "Your details completed / Thanks for sharing your responses. / Continue" -> back to My Profile. Persists across relaunch.
- Back (bottom) / top arrow with changes -> "Leave this survey? If you leave now, your answers won't be saved and you'll need to start again later." Leave / Continue.
  Leave discards. No changes -> leaves directly, no dialog.
- Locators: empty EditText has text=""; use label/following-sibling::EditText[1]. Done enabled = parent View enabled attr.

## Household (wizard "Question N out of 6", Back / Next, Done on last)
- Q1 radio (5): partner/family; others not family; mix; live with others but not share; I live alone. Selection NOT exposed in Android a11y tree (pixel check needed).
  !!! "I live alone" + Next submits Household immediately ("Household completed") and wipes person data.
- Q2 Household size (digits only, non-digits filtered): range 2..20 "Please enter a number between 2 and 20"; empty -> Next disabled.
  Next -> dialog "You have N people in your household (including yourself), is that correct?" Yes/No. No stays.
- Q3 "Aged 16 years or older?" + "Under 16 years old?": typing one auto-fills the other (size - value). Sum mismatch ->
  "The total number of people does not match the total in the household you mentioned in the previous screen (N)! Please check your answer."
  >10 -> "Maximum 10 allowed per field". 0 adults + all kids -> Next disabled, no message. Total count becomes 5 questions when under-16 = 0.
- Q4 Who's who (Info popup text, OK). Persons 16+: collapsible cards "Person 1: You", "Person 2"...; Name or alias*, Gender* (Male, Female, Non binary, Prefer not to say - note lowercase b),
  Birth year* (YYYY), Birth month* (MM). Empty name -> Next disabled. Year: "Enter a valid year (1900-2026)"; < 16 -> "Adult age must be 16 years of age or older."
  1900 accepted for adult (vs 100-year limit in Your details). Month: "Enter 1-12".
- Q5 Children under 16: Child N cards, same fields; >= 16 -> "Child age must be younger than 16 years of age."; year <= 2026.
- Q6 "Who is mainly responsible for the grocery shopping ?" options = adults (Me + names). Done -> "Household completed" dialog.
- Wizard Back goes to previous question.

## Employment (wizard; total depends on Q3/Q4 answers)
- Q1 "Who is the chief income earner in your household?" options = Household adults (Me + names, Person order). Button label "Done" on Q1 but it goes to Q2 -> DEFECT (user confirmed: must be "Next").
- Q2 "What is your combined household income per annum?" (+ "Include wages, bonuses, pension, welfare, benefits etc.")
  £0 - £9,999 / £10,000 - £19,999 / ... / £60,000 - £69,999 / £70,000+ / Prefer not to say
- Q3 "What is the Highest Earner’s employment status?" Employed - over 30 / 8-29 / under 8 hours a week, Full time education, Retired,
  Not working – looking for work, Not working – not looking for work.
  Branches: Employed* -> 11 questions; Full time education / Not working* -> Q3 is last ("Question 3 out of 3", Done submits);
  Retired -> "Question 4 out of 4" (Q4 = state benefits question, Done) but state benefits = No -> 10 questions.
- Q4 "Is the Highest Earner currently working, or have they worked in the last 6 months?" Yes/No (no branch for Employed)
- Q5 "Is the Highest Earner on state benefits or state pension only?" Yes/No (no branch). Note: Employed + benefits only = Yes accepted (logic).
- Q6 "What is the Highest Earner's most recent or current occupation? " free text (placeholder "Enter occupation...")
- Q7 "What type of company does the Highest Earner work for?" free text ("Enter company type...")
- Q9 "Does the Highest Earner have any qualifications?" + "Type the highest qualification obtained" free text ("Enter your qualification...")
  -> no way to answer "no qualifications" (logic gap).
- Free text Q6/Q7/Q9: empty -> Next disabled; 1 char -> "Please enter at least 2 characters"; spaces-only, "@@@", 300 chars accepted (no trim / no max).
- Q8 "Is the Highest Earner’s job manual or non-manual?" Manual / Non-manual
- Q10 "What is the size of the workforce at the Highest Earner’s place of work?" 1 - 24 / 25 - 199 / 200 or more
- Q11 "How many staff is the Highest Earner responsible for?" None / 1 - 4 / 5 - 9 / 10 - 24 / 25 - 199 / 200 or more. Done -> "Employment completed".
- Answers of skipped questions are kept locally (switching back to Employed restores them).

## Pets (2 questions)
- Q1 "How many dogs are in your household?" numeric stepper (type or up/down), helper "Please select how many dogs are in your household."
  0 -> details hidden, Next enabled. Empty -> details stay visible, Next enabled (suspicious). 1 -> singular "How old is your dog?" /
  "What size/weight is your dog?". >1 -> "How many of your dogs are less than 18 months old?" (stepper "Select number",
  "Only include dogs younger than 18 months."; > dogs -> "Cannot exceed the total number of dogs."), youngest/oldest age dropdowns
  (Less than 1 year, From 1 to 3, From 4 to 7, From 8 to 9, From 10 to 13, 14 years and older), "Size/Weight details" smallest/largest
  (Toy – Up to 4.9 kgs, Small – 5 to 10.9, Medium – 11 to 25.9, Large – 26 to 44.9, Very Large – Over 45 kgs).
  Dependencies: young count > 0 -> youngest only "Less than 1 year"; largest options >= smallest; oldest >= youngest.
  No max on dog count (99 accepted). Changing the count resets the details (CORRECTED in run 3: going back does NOT restore them).
- Q2 "How many cats are in your household?" same stepper; age details youngest/oldest (Less than 1 year, From 1 to 3, From 4 to 7,
  8 years and older), no size. youngest <= oldest both ways. 0 -> details hidden. Done -> "Pets completed".

## Shopping details (single page, no counter)
- "What loyalty cards do you own?" checkboxes: Tesco, Asda, Sainsbury's, Morrisons, Waitrose, Co-op, M&S, Aldi, Lidl, Iceland, Boots,
  Superdrug, Ocado, Amazon Prime, None of them. "None of them" is exclusive (clears others; picking a store clears it). Nothing -> Done disabled.
  Done -> "Shopping details completed / Thanks for sharing your responses" (no full stop, others have one).

## Cross-option dependencies (verified)
- Your details First Name / Gender / DOB (year, month) -> Household Q4 "Person 1: You" (read-only, enabled=false), synced after save.
- Household adult names/order -> Household Q6 and Employment Q1 options (rename shows immediately; selection kept).
- Household Q3 under-16 = 0 -> 5 questions (no children page).

## Fresh account (pooled akashshoppix+ce1796639785924, not submitted)
- My Profile: banner "Complete your profile" / "You're almost there. Complete the remaining sections to start redeeming rewards." with steps 1..5.
- Subtitles: "Let's get to know you", "Tell us about your household", "Tell us about your work", "Tell us about your pets", "Tell us how you shop".
- Locked = card View enabled=false (greyed); tapping a locked card does nothing.
- Your details empty: placeholders "Enter First Name", "Enter Last Name", "Please select a option" (grammar), "DD/MM/YYYY", Phone Number (Home)/(Mobile),
  Postcode, Address Line 1..4; Done disabled.
- NOT done: unlock order after first submit (would change the pooled account).
- Completed account banner: "You're all set!" / "You're ready to start earning and redeeming your rewards." with 5 ticks.
- My Profile "Privacy policy" link -> "Privacy Policy" page (same as menu legal page).

## Unlock order (new account akashshoppix+dm1796805396439@gmail.com, artifacts\state\demographics_account.stage.android.local.json, now fully completed)
- Registration -> onboarding "We are Shoppix!" Skip -> app stuck on "Loading..." > 60 s; relaunch shows home (observation).
- Strictly sequential: Your details -> Household -> Employment -> Pets -> Shopping details (each card enabled only after the previous is submitted).
- Banner: none done "Complete your profile / You're almost there. Complete the remaining sections to start redeeming rewards." (steps 1..5);
  after Your details "You're almost there / Complete the remaining sections to start redeeming rewards." (step 1 ticked); all done "You're all set!".
- Fresh Household Q1: no option preselected, Next disabled, "Question 1 out of 2".
- "I live alone" (fresh) -> Q2 of 2 "What is the main shopper's ethnicity?" + sensitive-info note; group dropdown "Select ethnicity group":
  White (British | Irish | Any other white background), Asian or Asian British (Indian | Pakistani | Bangladeshi | Any other Asian background),
  Mixed (White and Black Caribbean | White and Black African | White and Asian | Any other mixed background),
  Black or Black British (Caribbean | African | Any other Black background), Chinese, Other ethnic groups, I would prefer not to answer (no sub-question).
  Sub-question "Which <group> background best describes the main shopper?" with "Select ethnicity"; Done disabled until sub chosen.
  OPEN QUESTION: on the .env account "I live alone" + Next submitted at once (no ethnicity question), and the share-household path never asks ethnicity.
- Employment when "I live alone": chief earner question skipped -> starts with income, "Question 1 out of 10", button "Next" (correct here).
- Fresh Pets: dogs and cats prefilled 0 -> Next/Done enabled straight away.
- Fresh Shopping details: nothing selected, Done disabled.

## User decisions (09/12/2026)
- Defects: Employment Q1 "Done" label; first name letters+digits accepted; Address Line 1 symbols only accepted; phone format/min length;
  adult birth year 1900 accepted (vs 100-year limit); free text spaces-only / no max length; text issues ("Please select a option",
  "Non binary" vs "Non Binary", missing full stop, no My Profile title).
- Intended: Q9 no "no qualification" option; Employed + benefits only; Pets no max / empty count; branch answers submit without confirm.
- Parallel runs (Android + iOS together) must not share demographics accounts: one account per run profile.


## Discovery run 3 (09/12/2026 15:30-16:00, dm account + 2 registrations)
### Registration Loading
- Account 1 (onboarding Next x3 -> last screen "Swap tokens" with "Explore" / "Get snapping"; Explore) -> home in ~6 s.
- Account 2 (Skip on first onboarding screen) -> "Loading..." ~3 s -> home in ~5 s.
- => the earlier > 60 s Loading was a one-off (most likely server). New unsubmitted accounts saved per profile:
  demographics_account.stage.ios.browserstack.json, demographics_account.stage.android.browserstack.json.
### Ethnicity (grocery question)
- Grocery answer unchanged -> Q6 "6 out of 6" Done, no ethnicity.
- Changing grocery to another person -> counter "6 out of 7", button Next, Q7 ethnicity appears EMPTY (old answer never prefilled), Done disabled until group (+ sub) chosen.
- Switching back to the saved person -> ethnicity question removed again ("6 out of 6").
- Fresh account: first Household submit always asks ethnicity (grocery set for the first time; for live alone/not share it is Q2 of 2).
### Household size / persons
- Changing household size clears Q3 (both fields empty, placeholder "Enter number", counter falls to 5 while empty).
- Reducing adults: extra person cards stay with a "Delete" icon (content-desc Delete). Next disabled until enough members are marked;
  tapping Delete marks the card (red icon, "This member will be deleted from your household"); tapping again unmarks (toggle).
- Increasing adults: new empty Person card (deleted members' data does not come back).
- "I live with others but do not share household" = like I live alone: "Question 1 out of 1", Done submits; persons and children are wiped
  (going back to share household starts Q2..Q5 empty).
- Household Q1 other share options ("others not family", "mix") -> same 6-question flow.
### Employment dependencies
- Chief earner question appears only when Household has 2+ adults; it is Q1 with label "Done" in every case (defect).
- Changing chief earner -> all later answers blank (Q2+); switching back before saving restores; after saving, the other person's answers are gone.
- Removing the chief earner from Household -> Employment card text "Reconfirm information about your work" (grey border, not Completed),
  Employment restarts empty from income. My Profile banner still shows 5 ticks + "You're all set!" (ask user).
- Adding an adult -> Employment stays Completed, chief earner Q appears with Me preselected.
- Retired: benefits unanswered -> "4 out of 10" Next; Yes -> "4 out of 4" Done; No -> 10 questions.
### Your details -> Household
- Gender change syncs to Person 1; Household stays Completed (no reconfirm).
### Pets
- Stepper up/down arrows work, min 0.
- Dog count 1 -> singular questions; 2 -> youngest/oldest + sizes; 3+ -> also "How many ... less than 18 months old?".
- < 18 months = 0 -> youngest list excludes "Less than 1 year"; > 0 -> youngest list limited (Less than 1 year / From 1 to 3 years).
- Oldest list >= youngest; youngest list <= oldest; largest size list >= smallest.
- LOGIC GAP: all 3 dogs < 18 months but youngest "1 to 3 years" and oldest "10 to 13 years" kept and accepted (selections not re-validated).
### Navigation
- System back with unsaved change -> Leave dialog; after typing the original value back -> no dialog (compares values).
- Wizard Q1 bottom Back: no change -> leaves directly; change -> Leave dialog. Leave discards.
- Persistence after relaunch verified (dm Household persons, child, grocery).
### dm account final state
- Your details Demo Tester Male 15/06/1990 E16AN "1 Test Street"; Household share partner, size 3, adults 2 (Demo, Partner F 1995/3), child Kid M 2020/5,
  grocery Me, ethnicity Mixed / White and Asian; Employment chief Me, income £0 - £9,999, Full time education; Pets 0/0; Shopping None of them.
- Note: before run 3 the dm Household had names "Bdhdbd"/"nshsb" entered manually outside this session.

## Run 4 (09/12/2026 16:55-17:20) re-verification
### Pets "logic gap" - corrected
- Natural order (dogs 3 -> "< 18 months" 3 -> youngest -> oldest): youngest AND oldest offer only "Less than 1 year". Logic correct.
- Gap only when ages are chosen first and the "< 18 months" count is raised afterwards:
  dogs 3, young 0, youngest "From 1 to 3 years", oldest "From 10 to 13 years", sizes, then young 3 -> old selections stay, Next enabled, Q2 reached.
  (Oldest dropdown then lists only the stale value "From 10 to 13 years".)
### Chief earner "Done" label - root cause
- Q1 with no selection (first time, 2+ adults): "Next" disabled. Selecting any person flips label to "Done"; tapping it opens Q2.
- Seen: .env (3 adults, 11 Qs), dm saved Me (3 Qs) and Partner (11 Qs), new account first time (Hubby, 11 Qs).
- Single-adult households have no chief earner Q; Q1 = income with "Next" (correct).
### Banner vs Reconfirm - reproduced, persists after relaunch
- chief earner = Partner saved -> Household delete Partner -> Employment card "Reconfirm information about your work",
  banner still 5 ticks + "You're all set! / You're ready to start earning and redeeming your rewards."
### First-time Household, share household (new account)
- Q1 counter "Question 1 out of 3" before size; kids 0 -> 6 questions: Q4 persons, Q5 grocery (nothing preselected, Next disabled), Q6 ethnicity.
### Account states
- dm: restored (Demo + Partner + Kid, grocery Me, Employment chief Me / £0-9,999 / Full time education, Pets 0/0, Shopping None).
- android.browserstack (akashshoppix+dm1796810116546): Your details "Second Tester" F 20/03/1985 SW1A 1AA; Household share, Hubby M 1983/7, grocery Me, ethnicity Chinese;
  Employment / Pets / Shopping NOT submitted.
- ios.browserstack (akashshoppix+dm1796810116403): registered only, nothing submitted.

## User decisions (09/12/2026 17:29)
- Pets: stale ages after raising "< 18 months" count = NOT a defect.
- Banner "You're all set!" while Employment needs reconfirm = known issue, expected.
- Defect list: Employment chief-earner Q1 "Done" label (all paths), first name digits, address symbols only, phone format/min length,
  adult birth year 1900, free text spaces-only/no max, text issues.

## Run 5 (09/12/2026 17:45-18:35) - B items, dm account
- B1 grocery person deleted (grocery Partner + ethnicity White/Irish saved, then Partner deleted): grocery auto "Me", counter "6 of 7", ethnicity asked again EMPTY.
- B2 children: raising kids adds an empty Child card (existing kept); lowering kids shows Delete on child cards, Next disabled until marked.
  After save children are re-ordered (Baby 2024 became Child 1, Kid 2020 Child 2) - youngest first (observation).
- B3 marking: only as many members as must go can be marked; marking another unmarks the previous one (radio-like). Next enabled once exactly N marked.
- B4 ethnicity: changing group after a sub-option resets the sub ("Select ethnicity"), Done disabled.
- B5 Employment: after saving a short path (Full time education) and switching to Employed, all long-path answers are blank (not kept on server).
  Also: removing a non-chief person -> Employment stays Completed.
- B6 cats: 1 -> "How old is your cat?" (Less than 1 year | From 1 to 3 years | From 4 to 7 years | 8 years and older); 2+ -> youngest/oldest; no <18 months, no size.
- B7 card collapse: tapping the person header collapses/expands; data kept; empty name while collapsed still keeps Next disabled.
- B8 Leave dialog: Employment mid-wizard, Pets (with change), Shopping (with change) -> "Leave this survey?". Pets Back/Next keeps answers.
- B9 background 5 s + resume keeps unsaved typed text; app kill -> relaunch home, unsaved change lost, saved data intact.
- B10 network (SKIPPED for suite per user): offline Done gives no feedback, nothing saved; online Done saves. Option pages open offline from cache.
- B11 logout/login -> Household and Shopping data persist.
- B12 max length: First/Last Name max 50 (51 -> "Please enter a valid first/last name"); Address Line 1/2 max 100 (101 -> "Please enter a valid address");
  Household alias: no limit (300 accepted), symbols/digits accepted -> DEFECT (user).
- B13 double tap Done/Next: not reproducible cleanly (no duplicate dialog seen) - not a scenario.
- NEW defect candidate: Shopping details "None of them" saved -> reopen shows nothing selected and Done disabled (stores like Tesco are prefilled correctly; persists after relaunch).
- Observation (unverified): Leave dialog after typing into Address Line 2 and clearing it again.
- dm final: Demo Tester M 15/06/1990; Household share, size 3 (Demo, Partner F 1995/3, Kid M 2020/5), grocery Me, ethnicity Asian/Indian;
  Employment chief Me, £0-9,999, Full time education; Pets 0/0; Shopping Tesco.
## User decisions 17:44
- Rewards gating: separate feature later. Household alias symbols/digits = defect. Cross-platform data = iOS phase scenario. Network tests: skip.

## iOS discovery (BrowserStack iPhone 17 / iOS 26, build 13.0.0 (261207065442), 09/12/2026 19:00-19:45)
Account: ios.browserstack (akashshoppix+dm1796810116403), filled from empty to baseline:
Ios Tester M 15/06/1990, E16AN -> lookup "14 Brushfield Street" + Line 4 London; Household share, size 3, Partner F 1995/3, Kid M 2020/5,
grocery Me, ethnicity Mixed / White and Asian; Employment chief Me, £0-9,999, Full time education; Pets 0/0; Shopping Tesco.
Raw: artifacts\discovery\ip\ (i*, j*). Helper: artifacts\tools\dhi.ps1.

### Locators / automation
- Menu button: predicate (name/label Menu); accessibility id lookups by label often fail -> use predicate/xpath on name.
- My Profile: unlocked section = Button named "<Title>, <subtitle>" (completed: "<Title>, Completed"); locked = only StaticTexts (no Button).
- Option cards: Button with value="1" and traits "Selected" when selected (image label "Selected" / name checkmark.circle.fill; unselected image "circle").
- Checkboxes (Shopping): Button named "Square" unchecked, "Selected" value=1 checked.
- Text fields: XCUIElementTypeTextField in document order (Your details: 1 First, 2 Last, 3 DOB, 4 Home, 5 Mobile, 6 Postcode, 7-10 Address 1-4).
- Number pad has no return key: keyboard toolbar "Done" (//XCUIElementTypeToolbar//Button[@name='Done']) or a tap on the title area closes it.
- Steppers: "Go Up"/"Go Down" buttons. Delete person: Button label "Bin" (name trash / trash.fill when marked).
- Info button: "Household member information".
### Differences from Android (same build line)
Your details:
- Section headers "Personal Information" and "Address details"; postcode has a "Find" button; entering a postcode opens "Select your address"
  (search "Search address or street", "13 addresses found", "1 addresses found" grammar) - picking fills Address Line 1 and Line 4 (company name dropped). No manual option seen.
- Messages end with a full stop: "Please enter a valid first name." / "...last name."; 51 chars -> "First name must be 50 characters or fewer."
- DOB: no inline messages; on Done "Please enter a valid date." (00 day/month, 32/01, future, 1899); under 18 -> "You must be 18 or older to use Shoppix.";
  impossible dates (29/02/2001, 31/02/2000) -> Done disabled, no message; 09/12/1925 (101 today) ACCEPTED and saved (Android refuses).
Household:
- Fresh: Q1 "Question 1 out of 6"; size prefilled "1"; grocery "Me" preselected (Android: nothing).
- Confirm text "You have 3 people in your household (including yourself). Is this correct?" (Android "..., is that correct?").
- Size messages with full stop "Please enter a number between 2 and 20."; "2.5" -> 25 like Android.
- Q3: >10 or 0 adults -> "Please enter a number between 1 and 10." (Android: "Maximum 10 allowed per field" / no message); mismatch message same.
  Changing household size does NOT clear Q3 on iOS (Android clears).
- "Who’s who in your household?", "Persons aged 16 years or older", "Person 1- You" (read-only, enabled=false), "Children under 16 years old".
- Adult under 16 / year 2030 / month 13: no message, Next disabled (Android shows messages).
- Gender options "Non Binary" (same as Your details).
- Delete: "This member will be removed from your household." (Android "...deleted from your household").
Employment:
- Chief earner Q1: "Me" preselected, button stays "Next" for every option -> the "Done" label defect is ANDROID ONLY.
- Q6 occupation / Q7 company: "Search" field with suggestions (Engineer..., Information Technology & Software); free text also accepted.
  Q9 qualification "Search" field, no suggestions seen. 1 char -> "Please enter at least 2 characters." (full stop).
- Full time education: button Done but counter stays "Question 3 out of 11" (Android "3 out of 3").
Pets: young > dogs -> "This value cannot be more than the total number of dogs." (Android "Cannot exceed the total number of dogs.").
Shopping: success text "Thanks for sharing your responses." WITH full stop -> missing full stop is ANDROID ONLY. "None of them" saved -> reopen nothing selected (same as Android).
Same on both: leave dialog texts, ethnicity groups/sub-options, success dialogs, banner texts, subtitles, unlock order, option lists.
