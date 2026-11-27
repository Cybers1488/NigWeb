using Content.Client.Stylesheets.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets;

[CommonSheetlet]
public sealed class ItemListSheetlet : Sheetlet<PalettedStylesheet>
{
    private static StyleBoxTexture TileBox(Texture tex, Color modulate)
    {
        var box = new StyleBoxTexture
        {
            Texture = tex,
            Mode = StyleBoxTexture.StretchMode.Tile,
            Modulate = modulate,
        };
        box.SetContentMarginOverride(StyleBox.Margin.Left, 4);
        box.SetContentMarginOverride(StyleBox.Margin.Top, 2);
        box.SetContentMarginOverride(StyleBox.Margin.Right, 4);
        box.SetContentMarginOverride(StyleBox.Margin.Bottom, 2);
        return box;
    }

    public override StyleRule[] GetRules(PalettedStylesheet sheet, object config)
    {
        var grimeTex = sheet.GetTextureOr(new ResPath("lfwb_chat_panel.png"), NanotrasenStylesheet.TextureRoot);
        var btnTex = sheet.GetTextureOr(new ResPath("button_custom.png"), NanotrasenStylesheet.TextureRoot);

        var boxBackground = new StyleBoxTexture
        {
            Texture = grimeTex,
            Mode = StyleBoxTexture.StretchMode.Tile,
        };
        var boxItemBackground = TileBox(grimeTex, Color.White);
        var boxDisabled = TileBox(grimeTex, Color.FromHex("#a09a8e"));

        var boxSelected = new StyleBoxTexture
        {
            Texture = btnTex,
            Modulate = Color.White,
        };
        boxSelected.SetPatchMargin(StyleBox.Margin.All, 6);
        boxSelected.SetContentMarginOverride(StyleBox.Margin.Left, 4);
        boxSelected.SetContentMarginOverride(StyleBox.Margin.Top, 2);
        boxSelected.SetContentMarginOverride(StyleBox.Margin.Right, 4);
        boxSelected.SetContentMarginOverride(StyleBox.Margin.Bottom, 2);

        return
        [
            E<ItemList>()
                .Prop(ItemList.StylePropertyBackground, boxBackground)
                .Prop(ItemList.StylePropertyItemBackground, boxItemBackground)
                .Prop(ItemList.StylePropertyDisabledItemBackground, boxDisabled)
                .Prop(ItemList.StylePropertySelectedItemBackground, boxSelected),
        ];
    }
}
