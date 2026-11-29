# contributing

## project layout

Everything lives in the `Fort.ind UWP` folder

| folder / file | what's there |
|---|---|
| `App.xaml(.cs)` | kind of the home of this entire app |
| `AppConstants.cs` | shared constants ONLY (nav tags, settings keys, timings) - never inline these |
| `Assets\` | icons, tiles, splash images, and `sitemap.xml` for in-app search |
| `Helpers\` | small little helpers - `ColorHelper`, `Debouncer`, `LocalizedStrings`, `VisualTreeSearch`, `WebLauncher` |
| `Models\` | `SearchItem`, `GameGroup`, `UserProfile` |
| `Services\` | static "service" classes see the table below |
| `Strings\en-US\Resources.resw` | every display string in the app (see Localization below) |
| `Views\` | `MainPage` (split into several files, see below), `GamesPage`, `LoginPage`, `ProfilePage` - these are the pages you'd actually see |
| `Package.appxmanifest` | app identity, capabilities, protocol registration, tile config |
| `scripts\Install.ps1` | install script to save you like.. 10 seconds? |

## how to add something

There's no MVVM and no DI here - keep new code consistent with that!!!!

- New functionality generally goes into a static service class in `Services\`, called directly from a page's code-behind
- If you're adding a new nav section, follow the pattern in `MainPage.Navigation.cs`'s `ShowContent` method - most sections are just panels toggled by visibility; only add a "real" page (like `GamesPage`/`ProfilePage`/`SocialPage`) if you genuinely need frame-based navigation, e.g. a bounded-height control like `SemanticZoom` that an inline `ScrollViewer` can't give you
- If your feature should show up in search, add entries via `SearchCatalog`/`SearchItem` rather than inventing a separate search mechanism - see [search](./search.md)
- **Never hardcode a display string.** Every bit of user-visible text should live in /strings/ this is for localization purpouses :) 
