using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PGRDesktop.Characters;
using UnityEngine;

namespace PGRDesktop.Settings
{
    internal enum ShopCategory { Character, Skin, Scene, Gift }

    internal sealed class ShopProduct
    {
        public readonly ShopCategory Category;
        public readonly string Id;
        public readonly string ContentId;
        public readonly string Name;
        public readonly string Detail;
        public readonly string Art;
        public readonly int Price;
        public bool IsGift => Category == ShopCategory.Gift;

        private ShopProduct(ShopCategory category, string id, string contentId, string name, string detail, string art, int price)
        {
            Category = category;
            Id = id;
            ContentId = contentId;
            Name = name;
            Detail = detail;
            Art = art;
            Price = price;
        }

        internal static readonly IReadOnlyList<ShopProduct> Catalog = Array.AsReadOnly(new[]
        {
            new ShopProduct(ShopCategory.Character, "character:alpha-nimian", "alpha-nimian",
                "露西亚·逆冕", "含涂装 · 泛用式·终", "AlphaNimian", 1000),
            new ShopProduct(ShopCategory.Character, "character:liv-jimeng", "liv-jimeng",
                "丽芙·霁梦", "含涂装 · 泛用式·终", "LivJimeng", 1000),
            new ShopProduct(ShopCategory.Character, "character:selena-pianissimo", "selena-pianissimo",
                "赛琳娜·希声", "含涂装 · 泛用式·终", "Selena", 1000),
            new ShopProduct(ShopCategory.Skin, "skin:pyroath/" + LobbyActions.PyroathRadianceSkinId,
                "pyroath/" + LobbyActions.PyroathRadianceSkinId, "光耀颂赞", "适用角色 · 露西亚·誓炎", "Radiance", 1000),
            new ShopProduct(ShopCategory.Skin, "skin:pyroath/shimmer", "pyroath/shimmer",
                "粼海浮荧", "适用角色 · 露西亚·誓炎", "Shimmer", 1000),
            new ShopProduct(ShopCategory.Skin, "skin:pyroath/" + LobbyActions.PyroathDawnSkinId,
                "pyroath/" + LobbyActions.PyroathDawnSkinId, "拂晓长誓", "适用角色 · 露西亚·誓炎", "DawnOath", 5000),
            new ShopProduct(ShopCategory.Skin, "skin:selena-pianissimo/yaoxian",
                "selena-pianissimo/yaoxian", "曜弦游吟", "适用角色 · 赛琳娜·希声", "Yaoxian", 1000),
            new ShopProduct(ShopCategory.Skin, "skin:selena-pianissimo/xiguang",
                "selena-pianissimo/xiguang", "汐光曳影", "适用角色 · 赛琳娜·希声", "Xiguang", 1000),
            new ShopProduct(ShopCategory.Scene, "scene:homeland", "homeland",
                "家园", "地球观景舱", "Homeland", 1000),
            new ShopProduct(ShopCategory.Scene, "scene:" + LobbyActions.DawnWeddingSceneId, LobbyActions.DawnWeddingSceneId,
                "拂晓长誓 · 婚礼殿堂", "大厅场景 · 解锁涂装专属演出", "DawnWedding", 2000),
            new ShopProduct(ShopCategory.Gift, "gift:trust", null,
                "信赖礼物", "赠送给当前角色", "TrustGift", 100)
        });
    }

    // The home controller owns this instance and performs all transactions on Unity's main thread.
    internal sealed class ShopProgress
    {
        private const int Version = 1;
        private const long StarterBalance = 10000;
        private readonly string path;
        private State state;
        private long pendingInputs;
        private bool writeLocked;

        public long Balance => SaturatingAdd(state.Balance, pendingInputs);
        public long TotalInputs => SaturatingAdd(state.TotalInputs, pendingInputs);
        public string Error { get; private set; } = string.Empty;
        public bool CanWrite => !writeLocked;

        [Serializable]
        private sealed class State
        {
            public int Version;
            public long Balance;
            public long TotalInputs;
            public string[] Purchases;
        }

        // A null path keeps captures and isolated UI tests away from the player's profile.
        public ShopProgress(string path)
        {
            this.path = path;
            state = new State { Version = Version, Balance = StarterBalance, Purchases = Array.Empty<string>() };
            if (path == null)
                return;

            try
            {
                var main = Read(path);
                State backup = null;
                try
                {
                    backup = Read(path + ".bak");
                }
                catch (Exception ex) when (main != null && (ex is IOException || ex is UnauthorizedAccessException))
                {
                    Debug.LogWarning("[PGRDesktop] shop backup read failed: " + ex.Message);
                }
                if (main != null || backup != null)
                {
                    state = main == null || (backup != null && backup.Version > main.Version) ? backup : main;
                    if (state.Version > Version)
                        LockWrites("商城存档来自较新版本，请使用新版桌面。");
                }
                else if (File.Exists(path) || File.Exists(path + ".bak"))
                {
                    LockWrites("商城存档无法读取，请恢复存档后重启。");
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                LockWrites("无法访问商城存档。");
                Debug.LogWarning("[PGRDesktop] shop progress read failed: " + ex.Message);
            }
        }

        public bool Owns(string productId) => Array.IndexOf(state.Purchases, productId) >= 0;

        public bool OwnsSkin(string characterId, string skinId, string defaultSkinId)
        {
            if (skinId == defaultSkinId)
                return characterId == "pyroath" || Owns("character:" + characterId);
            return Owns("skin:" + characterId + "/" + skinId);
        }

        public bool OwnsScene(string sceneId) => sceneId == "hangar" || Owns("scene:" + sceneId);

        public void AddInputs(long count)
        {
            if (!writeLocked && count > 0)
                pendingInputs = SaturatingAdd(pendingInputs, count);
        }

        public void Flush()
        {
            if (pendingInputs > 0 && !writeLocked)
                Commit(Snapshot(state.Purchases, Balance));
        }

        public bool TryPurchase(string productId, out string message)
        {
            var product = ShopProduct.Catalog.FirstOrDefault(item => item.Id == productId);
            if (writeLocked)
                message = Error;
            else if (product == null)
                message = "商品已下架";
            else if (!product.IsGift && Owns(productId))
                message = "已拥有";
            else if (Balance < product.Price)
                message = "黑卡余额不足";
            else
            {
                var purchases = product.IsGift ? state.Purchases : state.Purchases.Append(productId).ToArray();
                if (Commit(Snapshot(purchases, Balance - product.Price)))
                {
                    message = product.IsGift ? "礼物已送出" : "已解锁 " + product.Name;
                    return true;
                }
                message = Error;
            }
            return false;
        }

        private State Snapshot(string[] purchases, long balance) => new State
        {
            Version = Version,
            Balance = balance,
            TotalInputs = TotalInputs,
            Purchases = purchases
        };

        private bool Commit(State next)
        {
            if (path != null)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                    var json = JsonUtility.ToJson(next, true);
                    WriteAtomic(path, json);
                    try
                    {
                        WriteAtomic(path + ".bak", json);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        Debug.LogWarning("[PGRDesktop] shop backup write failed: " + ex.Message);
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Error = "商城存档写入失败，请稍后重试。";
                    Debug.LogWarning("[PGRDesktop] shop progress write failed: " + ex.Message);
                    return false;
                }
            }
            state = next;
            pendingInputs = 0;
            Error = string.Empty;
            return true;
        }

        private static State Read(string source)
        {
            if (!File.Exists(source))
                return null;

            var json = File.ReadAllText(source);
            var data = new State { Balance = -1, TotalInputs = -1 };
            try
            {
                JsonUtility.FromJsonOverwrite(json, data);
            }
            catch (ArgumentException)
            {
                return null;
            }
            if (data.Version > Version)
            {
                // Preserve readable fields when an older app opens a newer save, and lock all writes.
                data.Balance = Math.Max(0, data.Balance);
                data.TotalInputs = Math.Max(0, data.TotalInputs);
                data.Purchases ??= Array.Empty<string>();
                return data;
            }
            return data.Version == Version && data.Balance >= 0 && data.TotalInputs >= 0 &&
                data.Purchases != null && data.Purchases.All(id => !string.IsNullOrWhiteSpace(id)) ? data : null;
        }

        private static void WriteAtomic(string destination, string json)
        {
            var temporary = destination + ".tmp";
            var bytes = System.Text.Encoding.UTF8.GetBytes(json);
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(destination))
                SettingsStore.ReplaceFile(temporary, destination);
            else
                File.Move(temporary, destination);
        }

        private void LockWrites(string error)
        {
            writeLocked = true;
            Error = error;
        }

        private static long SaturatingAdd(long a, long b) => b > long.MaxValue - a ? long.MaxValue : a + b;
    }
}
