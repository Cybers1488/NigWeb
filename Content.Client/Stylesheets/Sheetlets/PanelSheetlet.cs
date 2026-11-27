using Content.Client.Stylesheets.SheetletConfigs;
using Content.Client.Stylesheets.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets;

[CommonSheetlet]
public sealed class PanelSheetlet<T> : Sheetlet<T> where T : PalettedStylesheet, IButtonConfig
{
    public override StyleRule[] GetRules(T sheet, object config)
    {
        var grimeTex = sheet.GetTextureOr(new Robust.Shared.Utility.ResPath("lfwb_chat_panel.png"), NanotrasenStylesheet.TextureRoot);
        var panelBorderTex = sheet.GetTextureOr(new Robust.Shared.Utility.ResPath("nigweb_highlighted_panel.png"), NanotrasenStylesheet.TextureRoot);

        var boxLight = new StyleBoxTexture
        {
            Texture = grimeTex,
            Mode = StyleBoxTexture.StretchMode.Tile,
            Modulate = Color.FromHex("#e6e0d4"),
        };
        var boxDark = new StyleBoxTexture
        {
            Texture = grimeTex,
            Mode = StyleBoxTexture.StretchMode.Tile,
            Modulate = Color.FromHex("#c8c2b6"),
        };
        var boxBackgroundDark = new StyleBoxTexture
        {
            Texture = grimeTex,
            Mode = StyleBoxTexture.StretchMode.Tile,
        };
        var boxPositive = new StyleBoxFlat { BackgroundColor = sheet.PositivePalette.Background };
        var boxNegative = new StyleBoxFlat { BackgroundColor = sheet.NegativePalette.Background };
        var boxHighlight = new StyleBoxTexture
        {
            Texture = panelBorderTex,
        };
        boxHighlight.SetPatchMargin(StyleBox.Margin.All, 8);

        return
        [
            E<PanelContainer>().Class(StyleClass.PanelLight).Panel(boxLight),
            E<PanelContainer>().Class(StyleClass.PanelDark).Panel(boxDark),

            E<PanelContainer>().Class(StyleClass.Positive).Panel(boxPositive),
            E<PanelContainer>().Class(StyleClass.Negative).Panel(boxNegative),
            E<PanelContainer>().Class(StyleClass.Highlight).Panel(boxHighlight),

            E<PanelContainer>()
                .Class("BackgroundDark")
                .Prop(PanelContainer.StylePropertyPanel, boxBackgroundDark),

            // panels that have the same corner bezels as buttons
            E()
                .Class(StyleClass.BackgroundPanel)
                .Prop(PanelContainer.StylePropertyPanel, StyleBoxHelpers.BaseStyleBox(sheet))
                .Modulate(Color.White),
            E()
                .Class(StyleClass.BackgroundPanelOpenLeft)
                .Prop(PanelContainer.StylePropertyPanel, StyleBoxHelpers.OpenLeftStyleBox(sheet))
                .Modulate(Color.White),
            E()
                .Class(StyleClass.BackgroundPanelOpenRight)
                .Prop(PanelContainer.StylePropertyPanel, StyleBoxHelpers.OpenRightStyleBox(sheet))
                .Modulate(Color.White),
        ];
    }
}
