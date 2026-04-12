# Velocity Credit UI — API Documentation

> **Note**: The codebase uses `Archu.*` namespaces (inherited from the foundational architecture). These will be refactored to `VelocityCredit.*` in a future update.

> **Note**: The component library is currently named `Archu.Ui`. It will be renamed to `VelocityCredit.Ui` in a future update.

The DocFX configuration in this folder produces API reference material directly from the XML documentation comments that live alongside the Blazor components.

## Generate the Site

1. Restore the dotnet tools defined in `.config/dotnet-tools.json`:
   ```bash
   dotnet tool restore
   ```
2. Run DocFX against this configuration:
   ```bash
   dotnet docfx docs/archu-ui/docfx.json
   ```
3. Open the generated static site located at `docs/archu-ui/_site/index.html` in your browser.

DocFX uses the `Archu.Ui` project file as its metadata source, so any new XML comments added to components, pages, or services will automatically appear in the rendered documentation.
