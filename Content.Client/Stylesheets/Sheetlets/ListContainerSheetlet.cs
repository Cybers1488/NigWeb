using Content.Client.Stylesheets.SheetletConfigs;
using Content.Client.Stylesheets.Stylesheets;
using Content.Client.UserInterface.Controls;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets;

[CommonSheetlet]
public sealed class ListContainerSheetlet<T> : Sheetlet<T> where T : PalettedStylesheet, IButtonConfig, IIconConfig
{
    public override StyleRule[] GetRules(T sheet, object config)
    {
        var grimeTex = sheet.GetTextureOr(new ResPath("lfwb_chat_panel.png"), NanotrasenStylesheet.TextureRoot);
        var btnTex = sheet.GetTextureOr(new ResPath("button_custom.png"), NanotrasenStylesheet.TextureRoot);

        var normalBox = new StyleBoxTexture
        {
            Texture = grimeTex,
            Mode = StyleBoxTexture.StretchMode.Tile,
        };
        normalBox.SetContentMarginOverride(StyleBox.Margin.Left, 6);
        normalBox.SetContentMarginOverride(StyleBox.Margin.Top, 3);
        normalBox.SetContentMarginOverride(StyleBox.Margin.Right, 6);
        normalBox.SetContentMarginOverride(StyleBox.Margin.Bottom, 3);

        var activeBox = new StyleBoxTexture
        {
            Texture = btnTex,
        };
        activeBox.SetPatchMargin(StyleBox.Margin.All, 6);
        activeBox.SetContentMarginOverride(StyleBox.Margin.Left, 6);
        activeBox.SetContentMarginOverride(StyleBox.Margin.Top, 3);
        activeBox.SetContentMarginOverride(StyleBox.Margin.Right, 6);
        activeBox.SetContentMarginOverride(StyleBox.Margin.Bottom, 3);

        return
        [
            E<ContainerButton>()
                .Class(ListContainer.StyleClassListContainerButton)
                .Box(normalBox),
            E<ContainerButton>()
                .Class(ListContainer.StyleClassListContainerButton)
                .PseudoNormal()
                .Modulate(Color.FromHex("#9e9688")),
            E<ContainerButton>()
                .Class(ListContainer.StyleClassListContainerButton)
                .PseudoHovered()
                .Box(activeBox)
                .Modulate(Color.FromHex("#c8b89a")),
            E<ContainerButton>()
                .Class(ListContainer.StyleClassListContainerButton)
                .PseudoPressed()
                .Box(activeBox)
                .Modulate(Color.FromHex("#dfcca8")),
            E<ContainerButton>()
                .Class(ListContainer.StyleClassListContainerButton)
                .PseudoDisabled()
                .Box(normalBox)
                .Modulate(Color.FromHex("#5e5850")),
        ];
    }
}
