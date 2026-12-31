namespace ElementalBlacksmithStory.Events
{
    public readonly struct AppResumedEvent
    {
        public readonly double ElapsedSeconds;

        public AppResumedEvent(double elapsedSeconds)
        {
            ElapsedSeconds = elapsedSeconds;
        }
    }
}
