namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        void RequestConfigReset()
        {
            if(configClosing||auxiliaryPage!="config")return;
            // 0x2b930: control 0x36 -> dialog index 0x1b; 0x9a860 maps
            // that index to SYSMES 160. 0x2c810 case 8 resets only on acceptance.
            ConfirmNativeAction(160,()=>
            {
                if(configClosing||auxiliaryPage!="config")return;
                float scroll=1-configScroll.verticalNormalizedPosition;
                settings.values=(byte[])nativeUi.Data.defaults.Clone();StoreNativeSettings();
                configScrollPositions[configPage]=scroll;BuildConfigPage(configPage);
            });
        }
    }
}
