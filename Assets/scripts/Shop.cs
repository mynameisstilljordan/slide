using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Purchasing;

/// <summary>
/// The one in-app purchase: "remove_ads", a non-consumable (create it in Play Console with this exact id).
/// Bought or restored, it calls <see cref="Ads.SetRemoved"/>. Unity IAP v5 StoreController API.
/// </summary>
public static class Shop
{
    public const string RemoveAdsId = "remove_ads";

    static StoreController _store;
    static bool _connected;

    /// <summary>Localized price once the store answers, e.g. "$2.99"; null until then.</summary>
    public static string Price { get; private set; }

    /// <summary>Raised when the price arrives or a purchase finishes, so open screens can refresh.</summary>
    public static event Action Changed;

    /// <summary>Last purchase problem worth telling the player about (cleared on the next attempt).</summary>
    public static string Error { get; private set; }

    public static async void Init()
    {
        if (_store != null) return;
        try
        {
            _store = UnityIAPServices.StoreController();
            _store.OnPurchasePending += OnPending;
            _store.OnPurchaseConfirmed += OnConfirmed;
            _store.OnPurchaseFailed += OnFailed;
            _store.OnProductsFetched += OnProducts;
            _store.OnProductsFetchFailed += f => Debug.LogWarning("IAP products failed: " + f.FailureReason);
            _store.OnPurchasesFetched += OnPurchases;
            _store.OnPurchasesFetchFailed += f => Debug.LogWarning("IAP purchases failed: " + f.FailureReason);
            _store.OnStoreDisconnected += d => { _connected = false; Debug.LogWarning("IAP disconnected: " + d.Message); };
            _store.OnStoreConnected += () => _connected = true;

            await _store.Connect();
            _store.FetchProducts(new List<ProductDefinition> { new ProductDefinition(RemoveAdsId, ProductType.NonConsumable) });
        }
        catch (Exception e)
        {
            Debug.LogWarning("IAP unavailable: " + e.Message);
        }
    }

    public static bool CanBuy => _connected && _store?.GetProductById(RemoveAdsId)?.availableToPurchase == true;

    public static void BuyRemoveAds()
    {
        Error = null;
        if (Ads.Removed) return;
        if (!CanBuy) { Error = "STORE NOT AVAILABLE"; Changed?.Invoke(); Init(); return; }
        _store.PurchaseProduct(RemoveAdsId);
    }

    /// <summary>Google Play restores non-consumables on its own (FetchPurchases); this re-asks the store.</summary>
    public static void Restore()
    {
        Error = null;
        if (!_connected) { Init(); return; }
        _store.FetchPurchases();
    }

    static bool HasRemoveAds(Order o)
    {
        foreach (var item in o.CartOrdered.Items())
            if (item.Product?.definition?.id == RemoveAdsId) return true;
        return false;
    }

    static void OnProducts(List<Product> products)
    {
        foreach (var p in products)
            if (p.definition.id == RemoveAdsId) Price = p.metadata.localizedPriceString;
        _store.FetchPurchases(); // restores a purchase made on another device or before a reinstall
        Changed?.Invoke();
    }

    static void OnPurchases(Orders orders)
    {
        foreach (var o in orders.ConfirmedOrders)
            if (HasRemoveAds(o)) Ads.SetRemoved();
        foreach (var o in orders.PendingOrders)
            OnPending(o);
        Changed?.Invoke();
    }

    static void OnPending(PendingOrder order)
    {
        // nothing to deliver server-side: grant, then acknowledge (Play refunds unacknowledged purchases after 3 days)
        if (HasRemoveAds(order)) Ads.SetRemoved();
        _store.ConfirmPurchase(order);
    }

    static void OnConfirmed(Order order)
    {
        if (HasRemoveAds(order)) Ads.SetRemoved();
        Changed?.Invoke();
    }

    static void OnFailed(FailedOrder order)
    {
        if (order.FailureReason == PurchaseFailureReason.DuplicateTransaction && HasRemoveAds(order)) Ads.SetRemoved();
        else if (order.FailureReason != PurchaseFailureReason.UserCancelled) Error = "PURCHASE FAILED";
        Debug.LogWarning("IAP failed: " + order.FailureReason + " " + order.Details);
        Changed?.Invoke();
    }
}
