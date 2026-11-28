# VahidBlogTheme — minimal bilingual Orchard Core blog

A standalone, code-first theme with the Orchard Core Blog recipe's `Blog` and `BlogPost` content types.

## What is in this package?

- `VahidBlogTheme.csproj`, `Manifest.cs`: Orchard Core theme registration.
- `Views/Layout.liquid`: header, dynamic `main-menu`, font imports, light/dark mode, footer.
- `Views/Content-Blog.liquid`: compact blog introduction and post list.
- `Views/Blog-ListPart.liquid`: published post list and Orchard pager.
- `Views/Content-BlogPost.Summary.liquid`: compact post rows, descriptions and category.
- `Views/Content-BlogPost.liquid`: readable Markdown article layout **without** hero image.
- `Views/Menu.liquid`, `Views/MenuItem.liquid`: render existing Orchard menu with CSS-friendly markup.
- `wwwroot/styles/site.css`: full responsive design.
- `wwwroot/scripts/site.js`: mobile menu, theme switch, RTL auto-direction, copy-code buttons.

## Requirements / compatibility

The supplied `.csproj` targets **Orchard Core 3.0.1 / .NET 10**. If your site uses another version, **don't blindly upgrade your site**. Scaffold a theme using the Orchard project templates that match your installed Orchard Core version, then copy this package's `Views/`, `wwwroot/`, and `Manifest.cs` into that theme. Keep its scaffolded `.csproj`, and name the project **VahidBlogTheme** (since asset URLs use that name).

### Install (Orchard Core 3.0.1)

1. Back up your site and try locally/staging first.
2. Extract the `VahidBlogTheme/` folder alongside your Orchard Core website `.csproj` (not inside the website's `wwwroot`).
3. From your solution root run:

   ```bash
   dotnet add PATH/TO/YOUR-WEBAPP.csproj reference VahidBlogTheme/VahidBlogTheme.csproj
   dotnet build PATH/TO/YOUR-WEBAPP.csproj
   ```

   Replace the path with your actual CMS web app project.
4. Run the site, go to **Design → Themes**, enable **Vahid Blog — Minimal**, and set it as the **default site theme**.
5. If your site already contains admin-created Liquid templates such as `Layout`, `Content__BlogPost`, or `Content_Summary__BlogPost`, **back them up and disable/remove those overrides** before previewing the new theme: admin templates can take precedence over theme files.
6. Keep the existing `main-menu` alias and the Blog recipe's `Blog`, `BlogPost`, `ListPart`, and `MarkdownBodyPart` content model.

### Orchard Core older or different version

Follow the official theme generation instructions for the version of Orchard Core *you actually use*:

https://docs.orchardcore.net/en/main/getting-started/theme/

For 3.0.1 specifically you can use:

```bash
dotnet new install OrchardCore.ProjectTemplates@3.0.1
dotnet new octheme -n VahidBlogTheme
```

Then overwrite the generated project's `Manifest.cs` and copy the `Views/` and `wwwroot/` folders from this package. Keep the **generated** `.csproj`.

## Content model assumptions

The blog list is based on the `Blog` content type's `ListPart`. Posts are `BlogPost` items. Article text uses `MarkdownBodyPart` (and supports `HtmlBodyPart` if present). Subtitle and taxonomy parts follow the standard Blog recipe names (`BlogPost.Subtitle`, `BlogPost.Category`, `BlogPost.Tags`). If you've changed part or field names, update the corresponding views. Dates currently use `CreatedUtc` like the default Blog recipe; adjust them if your site has a separate original publication date.

The homepage will adopt the design when your Orchard Core Home Route points to the Blog content item. The theme does **not** change routing or create new content.

## Important differences from TheBlogTheme

- Does **not** render the existing Footer widgets by default because the Blog recipe widget can show 'Your Website 2021'. To keep your current footer widgets, add `{% render_section "Footer", required: false %}` in `Views/Layout.liquid` inside the new footer, and update the widgets from the admin UI.
- No forced header image: old post images remain stored in Orchard but are not displayed in the hero area.
- The blog introduction is hardcoded English copy in `Views/Content-Blog.liquid`; translate or replace it as needed.
- Google Fonts are used for easy initial setup. To self-host, download Inter, Vazirmatn and JetBrains Mono in WOFF2 format and replace the font links with `@font-face` declarations. No font files are distributed here.
- Persian post direction is inferred in the frontend from Persian characters in the post title, unless an explicit content culture is already defined. For best semantic accuracy use Orchard localization / `lang=fa` / `dir=rtl` on Persian content.
- No new search engine, syntax-highlighting library, taxonomy filters or reading-time calculation are added in v1. Browser-native styling and a copy-code feature are provided.

## Smoke test before going live

1. Verify the site homepage shows posts (if not, confirm Blog has `ListPart` and check whether an admin override exists).
2. Open one English post and one Persian post. Check heading direction, lists, links and code blocks.
3. Open a post with a code fence. Confirm it scrolls horizontally and the Copy button works on HTTPS/localhost.
4. Test mobile navigation at 375 px width, plus keyboard focus and the theme switch.
5. Check external links, categories/tags, pagination, and widgets used elsewhere on the site.
6. Roll back quickly from Design → Themes by setting **TheBlogTheme** as default again.

## Customize quickly

- Colors: top of `wwwroot/styles/site.css` (`:root` and `[data-theme="dark"]`).
- Site brand / footer: `Views/Layout.liquid`.
- Article spacing and titles: `.article-header`, `.article-title`, `.prose` in CSS.
- Homepage copy: `Views/Content-Blog.liquid`.
- Navigation items: keep editing the existing Orchard Core `main-menu` content item.

## Sources

- Official getting started: https://docs.orchardcore.net/en/main/getting-started/theme/
- Theme rendering: https://docs.orchardcore.net/en/latest/reference/modules/Themes/
- Menu Liquid shapes: https://docs.orchardcore.net/en/stable/reference/modules/Menu/
- Resources: https://docs.orchardcore.net/en/latest/reference/modules/Resources/
- ListPart template: https://docs.orchardcore.net/en/latest/reference/modules/Lists/

This starter has been checked structurally but **not compiled or runtime-tested**: .NET SDK/Orchard Core are unavailable in the creation environment.
