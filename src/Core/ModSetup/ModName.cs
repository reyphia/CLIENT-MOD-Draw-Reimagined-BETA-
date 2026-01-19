using DuckGame;
using ModName.Menus;

namespace ModName.Core.ModSetup
{
    public class ModName : ClientMod
    {
        
        public static ModName Instance;

        public ModName()
        {
            Instance = this; 
            ModInitialize = new ModInitialize(this);
        }

        private ModInitialize ModInitialize { get; }

        protected override void OnPreInitialize()
        {
            base.OnPreInitialize();
            ModInitialize.PreInitialize();
        }

        protected override void OnPostInitialize()
        {
            ModInitialize.PostInitialize();
            base.OnPostInitialize();

            
            TennisSystem.Initialize();
        }
    }
}