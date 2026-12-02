# Shoppix MobileApp Automation (C#)

Android and iOS UI automation using C#, Appium, Reqnroll (BDD) and NUnit. This
is the C# port of the original Python (pytest + pytest-bdd) suite. Android runs
locally or on BrowserStack; iOS runs on BrowserStack App Automate.

## Stack
- .NET (targets `net10.0`) + Appium.WebDriver 5.x
- Reqnroll.NUnit (Gherkin / BDD) + NUnit 3
- POM-style page objects
- JSON-based run profiles and test data
- Allure reporting (`Allure.Reqnroll`)

## Folder layout
- `Features/`: Gherkin `.feature` files (plus Reqnroll-generated `.feature.cs`)
- `Steps/`: Reqnroll step bindings
- `Src/Core/`: config loader, driver factory, APK/activity resolvers
- `Src/Pages/`: page objects (`BasePage` holds shared waits/gestures); platform-specific locators live in `*.Ios.cs` / `*.Android.cs` subclasses resolved by `Src/Support/PageFactory.cs`
- `Src/Support/`: lifecycle hooks, shared session state, step helpers
- `Configs/Profiles/`: execution profiles
- `Data/Login/`: test data
- `artifacts/screenshots/`: failure screenshots + page source
- `allure-results/`: Allure output

## Feature execution order
`Features/FeatureExecutionOrder.cs` pins the end-to-end order the Python suite
enforced via `conftest.py`:
Welcome -> WaitingList (RegistrationFlowWithWaitingListEnabled) -> Registration -> Login.

## Notes
- APK is resolved from the latest dated folder under:
  `C:/Users/akash.naykude/source/Shoppix android Build APKs`
- Expected APK filename: `Shoppix.apk`
- Real credentials must be provided via `.env` only (never commit real secrets).

## Local setup
1. Restore dependencies:
   `dotnet restore`
2. Create `.env` from `.env.example` and set at least:
   - `SHOPPIX_LOGIN_EMAIL`
   - `SHOPPIX_LOGIN_PASSWORD`
3. Start the Appium server on port 4723.
4. Connect an Android device via adb (USB debugging enabled); confirm with `adb devices`.
5. Ensure the `appium:udid` in `Configs/Profiles/stage.android.local.json` matches the device.

## BrowserStack execution policy (IMPORTANT — default platform)

There is **no Mac machine available** for local iOS testing, so BrowserStack
exists primarily to cover **iOS**. Therefore:

- **"Run on BrowserStack" (unqualified) ALWAYS means iOS first.** Default to the
  `stage.ios.browserstack` profile and exclude Android-only scenarios:
  `$env:RUN_PROFILE="stage.ios.browserstack"; dotnet test --filter "TestCategory!=android"`
- **Run Android on BrowserStack only when Android is explicitly requested.** Then
  use `stage.android.browserstack`:
  `$env:RUN_PROFILE="stage.android.browserstack"; dotnet test`

In short: BrowserStack = iOS unless the request explicitly says Android.

## Run commands
- Build:
  `dotnet build`
- List all discovered tests:
  `dotnet test --list-tests`
- Run the full suite:
  `dotnet test`
- Run only the Welcome feature:
  `dotnet test --filter "TestCategory=welcome"`
- Run a single scenario by name:
  `dotnet test --filter "Name=WelcomeScreenLoadsWithExpectedUIContent"`

Feature categories available for `--filter "TestCategory=..."`:
`welcome`, `waitlist_registration`, `registration`, `login`.

## Platform-specific scenarios (`@android`)

Some scenarios exercise behaviour that only exists on Android — currently the
hardware/Android **Back** button (iOS has no equivalent, so these are either
impossible or meaningless on iOS). They are tagged `@android`, which Reqnroll
maps to the NUnit category `android`.

Exclude them when running on iOS so the run stays clean:

- Full iOS run (BrowserStack), skipping Android-only scenarios:
  `$env:RUN_PROFILE="stage.ios.browserstack"; dotnet test --filter "TestCategory!=android"`
- Combine with another selector, e.g. only the Welcome feature on iOS:
  `$env:RUN_PROFILE="stage.ios.browserstack"; dotnet test --filter "TestCategory=welcome&TestCategory!=android"`

Android runs need no change — they run every scenario, including `@android`.

Scenarios currently tagged `@android`:
- Welcome — *Back from login returns user to welcome*
- Welcome — *Welcome screen supports back press without crashing*
- Login — *Login screen back press behavior is handled correctly*
- Forgot Password — *Android back from forgot password returns to login*
- Registration — *Registration screen back press behavior is handled correctly*
