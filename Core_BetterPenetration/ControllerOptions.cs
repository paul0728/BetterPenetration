#if STUDIO
namespace Core_BetterPenetration
{
    class ControllerOptions
    {
        internal enum AutoTarget
        {
            None,   // 使用場景設定
            Off,
            Vaginal,
            Anal,
            Oral
        }

        internal AutoTarget danAutoTarget;

        public ControllerOptions(AutoTarget danAutoTarget)
        {
            this.danAutoTarget = danAutoTarget;
        }
    }
}
#endif
