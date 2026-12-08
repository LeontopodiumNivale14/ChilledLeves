using ChilledLeves.Utilities.LeveSheets;

namespace ChilledLeves.Config_Files
{
    internal class Config_Migrate
    {
        public static void UpdateConfig()
        {
            if (C.ConfigVersion == 1)
            {
                foreach (var leve in C.workList)
                {
                    C.LeveList[leve.LeveID] = leve.InputValue;
                }

                C.ConfigVersion = 2;
                C.SaveDebounced();
            }
        }
    }
}
