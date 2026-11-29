namespace Moonlit.Core
{
    // Original8d2e0/8e200 query926b0: the global RDST entered bitmap,
    // not the separate RDED completed bitmap. 48ac0 selects script260
    // before entering node485 and script110 afterwards;
    // 17ad0 can supply an explicit scene override. -1 means the title is accessible.
    public static class NativeStartupRoute
    {
        public const int PrologueNode=485;
        public const int FirstInstallScene=260;
        public const int StoryStartScene=110;
        public static int AutomaticScene(bool prologueEntered,int sceneOverride=-1)
            =>sceneOverride>=0?sceneOverride:prologueEntered?-1:FirstInstallScene;
        public static int NewGameScene(bool prologueEntered,int sceneOverride=-1)
            =>sceneOverride>=0?sceneOverride:prologueEntered?StoryStartScene:FirstInstallScene;
    }
}
