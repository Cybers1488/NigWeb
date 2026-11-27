using Content.Client.Stylesheets.Stylesheets;
using Content.Client.UserInterface.Controls.FancyTree;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets;

[CommonSheetlet]
public sealed class FancyTreeSheetlet : Sheetlet<PalettedStylesheet>
{
    public override StyleRule[] GetRules(PalettedStylesheet sheet, object config)
    {
        var grimeTex = sheet.GetTextureOr(new ResPath("lfwb_chat_panel.png"), NanotrasenStylesheet.TextureRoot);
        var btnTex = sheet.GetTextureOr(new ResPath("button_custom.png"), NanotrasenStylesheet.TextureRoot);

        var evenBox = new StyleBoxTexture
        {
            Texture = grimeTex,
            Mode = StyleBoxTexture.StretchMode.Tile,
            Modulate = Color.FromHex("#ebe5d8"),
        };

        var oddBox = new StyleBoxTexture
        {
            Texture = grimeTex,
            Mode = StyleBoxTexture.StretchMode.Tile,
            Modulate = Color.FromHex("#c6c0b4"),
        };

        var selectedBox = new StyleBoxTexture
        {
            Texture = btnTex,
            Modulate = Color.White,
        };
        selectedBox.SetPatchMargin(StyleBox.Margin.All, 6);

        var hoverBox = new StyleBoxTexture
        {
            Texture = btnTex,
            Modulate = Color.FromHex("#dcd4c0"),
        };
        hoverBox.SetPatchMargin(StyleBox.Margin.All, 6);

        return
        [
            E<ContainerButton>()
                .Identifier(TreeItem.StyleIdentifierTreeButton)
                .Class(TreeItem.StyleClassEvenRow)
                .Prop(ContainerButton.StylePropertyStyleBox, evenBox),
            E<ContainerButton>()
                .Identifier(TreeItem.StyleIdentifierTreeButton)
                .Class(TreeItem.StyleClassOddRow)
                .Prop(ContainerButton.StylePropertyStyleBox, oddBox),

            E<ContainerButton>()
                .Identifier(TreeItem.StyleIdentifierTreeButton)
                .Class(TreeItem.StyleClassSelected)
                .Prop(ContainerButton.StylePropertyStyleBox, selectedBox),

            E<ContainerButton>()
                .Identifier(TreeItem.StyleIdentifierTreeButton)
                .Pseudo(ContainerButton.StylePseudoClassHover)
                .Prop(ContainerButton.StylePropertyStyleBox, hoverBox),
        ];
    }
}
