using System;

namespace SniperDuel.App
{
    /// <summary>Ads, behind one small door: an ad network is added by writing one class and setting <see cref="Shop.Ads"/>.</summary>
    public interface IAdService
    {
        bool RewardedReady { get; }
        bool InterstitialReady { get; }
        /// <param name="done">True when it was watched to the end. Always called, on the main thread.</param>
        void ShowRewarded(string placement, Action<bool> done);
        void ShowInterstitial(Action done);
    }

    /// <summary>Real-money purchases. Goods are only handed out after a server has checked the receipt.</summary>
    public interface IStoreService
    {
        bool Ready { get; }
        string Price(string productId);
        /// <param name="done">Null when bought, else the reason.</param>
        void Buy(string productId, Action<string> done);
    }

    /// <summary>What sells and shows ads in this build. Nothing yet, so nothing about it can be seen in the game.</summary>
    public static class Shop
    {
        public static IAdService Ads { get; set; } = new Nothing();
        public static IStoreService Store { get; set; } = new Nothing();

        sealed class Nothing : IAdService, IStoreService
        {
            public bool RewardedReady => false;
            public bool InterstitialReady => false;
            public bool Ready => false;
            public void ShowRewarded(string placement, Action<bool> done) => done(false);
            public void ShowInterstitial(Action done) => done();
            public string Price(string productId) => null;
            public void Buy(string productId, Action<string> done) => done("Not available");
        }
    }
}
