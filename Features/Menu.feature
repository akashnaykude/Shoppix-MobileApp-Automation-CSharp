# Hamburger menu: the menu screen, the pages it opens (FAQ, Tutorials, Terms and Conditions, Privacy Policy) and its two
# toggles. My Profile, Rewards and Settings have their own features; Sign Out is covered by the login flows of others.
#
# Accounts: whichever account is logged in (the .env account, or the kept fresh account while it is logged in). Toggles
# are always switched back to their original state. Camera permission is never granted. Checks inside a scenario do
# not stop it: its last step reports every failed check.

@menu
Feature: Hamburger menu

  @menu_screen
  Rule: Menu screen - Content, app version and navigation

    @ui @smoke @functional
    Scenario: Menu screen - Every option and toggle is shown in order with the app version below Sign Out
      Given user is logged in and on the menu
      Then menu should show every option and toggle in order with their descriptions
      And app version should be shown below Sign Out
      And menu back should return to home and the menu should open again
      And Android back from the menu should return to home

    @resilience @functional
    Scenario: Menu screen - Menu survives background and resume and a double tap opens an option only once
      Given user is logged in and on the menu
      When app is sent to background
      And app is brought to foreground
      Then menu should be displayed
      And a double tap on FAQ should open it only once

  @faq
  Rule: FAQ - Questions expand and collapse and "Click here" opens the full FAQ page in the app

    @functional
    Scenario: FAQ - Answers expand and collapse and the full FAQ page opens its sections inside the app
      Given user is logged in and on the menu
      When user opens "FAQ" from the menu
      Then FAQ should show its questions
      And an FAQ answer should expand and collapse
      When user opens the full FAQ page with "Click here"
      Then full FAQ page should show every section inside the app
      And an FAQ section button should jump to its section
      And back should return from the full FAQ page to the FAQ and then to the menu

  @tutorials
  Rule: Tutorials - How-To guides, their buttons and the videos

    # Get snapping opens the camera flow, which is left without granting the camera.
    @functional
    Scenario: Tutorials - How Shoppix works walkthrough Skip, Next, Explore and Get snapping work
      Given user is logged in and on the menu
      When user opens How-To from Tutorials
      Then How-To should list every guide
      And How Shoppix works Skip should return to the How-To list
      And How Shoppix works should show its 4 pages with Next and Explore should return to the How-To list
      And How Shoppix works Get snapping should open the camera flow and the user should get back to How-To

    @functional
    Scenario: Tutorials - Every How-To guide shows its content and its button opens the right screen
      Given user is logged in and on the menu
      When user opens How-To from Tutorials
      Then every How-To guide should show its content and its button should open the right screen
        | Guide                   | Content                                     | Button              | Opens            |
        | Sending receipts        | Snap it, forward it, upload it              | Get Tokens          | Online           |
        | Snap receipts           | Get the perfect shot                        | Start snapping      | Camera           |
        | Forward email receipts  | Send your email receipts                    | Get Tokens          | Online           |
        | Passive                 | Link your email account                     |                     |                  |
        | Upload digital receipts | Send your digital receipts                  | Get Tokens          | Online           |
        | Complete surveys        | Share your opinion, earn tokens             |                     |                  |
        | Get rewards             | Every receipt brings you closer to a reward |                     |                  |
        | Shoppix challenge       | Weekly challenge                            | Start the challenge | WeeklyChallenge  |

    @functional
    Scenario: Tutorials - Watch videos opens the video inside the app and back returns to the menu
      Given user is logged in and on the menu
      When user opens Watch videos from Tutorials
      Then Watch videos should list "Digital receipts from Gallery"
      And video "Digital receipts from Gallery" should open inside the app
      And back should return from the video to the menu

  @terms_privacy
  Rule: Terms and Privacy - Both open inside the app with their current version and older versions

    @functional
    Scenario Outline: Terms and Privacy - <Page> opens inside the app with its current version and shows an older version
      Given user is logged in and on the menu
      When user opens "<Page>" from the menu
      Then "<Page>" should open inside the app with its heading and current version
      And choosing an older "<Page>" version should show that version
      And back should return from "<Page>" to the menu

      Examples:
        | Page                 |
        | Terms and Conditions |
        | Privacy Policy       |

  @menu_toggles
  Rule: Menu toggles - App Notifications and Send receipt via Wi-Fi keep their state until the user changes them

    # The toggles are saved per phone: the same account can show another state on another phone.
    @functional
    Scenario: Menu toggles - Both toggles keep the changed state after navigation, relaunch and a new login
      Given user is logged in and on the menu
      When user switches both menu toggles
      Then both menu toggles should show the changed state
      When user goes home and opens the menu again
      Then both menu toggles should show the changed state
      When app is relaunched and the menu is opened
      Then both menu toggles should show the changed state
      When user signs out, logs in again and opens the menu
      Then both menu toggles should show the changed state
      When user switches both menu toggles back
      Then both menu toggles should show their original state

    # iOS only. BrowserStack blocks the iOS Settings app, so notifications can only be refused on the permission prompt
    # of the first login after the app is installed: run this scenario alone on a new BrowserStack session
    # (TestCategory=notifications_denied). In a longer run the prompt was already allowed and the scenario is skipped.
    @ios @notifications_denied @negative
    Scenario: Menu toggles - App Notifications stays off and asks for the phone settings when iOS notifications are refused
      Given iOS notifications are refused for Shoppix and user is on the menu
      Then App Notifications toggle should be off
      When user switches App Notifications on
      Then notification permission dialog should offer Open Settings and Cancel
      When user cancels the notification permission dialog
      Then App Notifications toggle should be off

  # Fixed app defects (passed on every target in the A-Z regression 01/01/2027).
  Rule: How-To guides and legal links

    # Every How-To guide page showed "Back" as its title (fixed: iOS 261207065442, Android 1796633504).
    Scenario: No How-To guide page shows Back as its title
      Given user is logged in and on the menu
      When user opens How-To from Tutorials
      Then no How-To guide page should show Back as its title

    # Android showed other step texts than iOS on the Shoppix challenge guide (fixed: Android 1796633504).
    @android
    Scenario: Android Shoppix challenge guide shows the same steps as iOS
      Given user is logged in and on the menu
      When user opens How-To from Tutorials
      Then Shoppix challenge guide should show the steps of iOS

    # iOS opened the "Shoppix" link of the page header in Safari (passed on iOS 13.1.0 and Android 14.0.0).
    Scenario Outline: The Shoppix link on <Page> keeps the user inside the app
      Given user is logged in and on the menu
      When user opens "<Page>" from the menu
      Then the Shoppix link on "<Page>" should keep the user inside the app

      Examples:
        | Page                 |
        | Terms and Conditions |
        | Privacy Policy       |

    # Android showed another weekday (THU on a Sunday) (fixed: Android 1796633504). Days left counts to the next Monday
    # (Monday 7 ... Sunday 1).
    Scenario: Weekly challenge shows today and the days left until next Monday
      Given user is logged in and on the menu
      When user opens How-To from Tutorials
      Then Weekly challenge from the Shoppix challenge guide should show today and a correct days-left text

  # App defects waiting for a fix. Remove @ignore from a scenario once its fix ships and run it on every target.
  @known_defects
  Rule: Known defects - Pending app fixes

    # Android shows App Notifications on although the phone blocks Shoppix notifications, and switching it on does not
    # ask for the permission. Needs Shoppix notifications blocked in the phone settings and Android 13+ (POST_NOTIFICATIONS):
    # skipped on the Redmi (Android 10); checked on Android BrowserStack (Galaxy S23).
    @ignore @android @negative
    Scenario: Known defects - Android App Notifications is off and asks for the permission when the phone blocks notifications
      Given Android notifications are blocked for Shoppix and user is on the menu
      Then App Notifications toggle should be off
      When user switches App Notifications on
      Then Android notification permission dialog should be shown
      When user cancels the notification permission dialog
      Then App Notifications toggle should be off
