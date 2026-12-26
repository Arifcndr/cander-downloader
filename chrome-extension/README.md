# Cander Downloader 2.0

1. Bilgisayarda Cander Downloader 2.0’ı aç. Önceki sürüm açıksa önce sistem tepsisinden çık.
2. Chrome’da `chrome://extensions`, Edge’de `edge://extensions`, Brave’de `brave://extensions` sayfasını aç.
3. Geliştirici modunu aç. **Paketlenmemiş öğe yükle** düğmesinden güncel `chrome-extension` klasörünü seç. Bu klasör zaten yüklüyse uzantıyı yeniden yükle. Eski bir klasörden çalışan kopyayı devre dışı bırak. Açık sayfaları yenile.
4. İndirme iznin olan bir video veya sesi oynat. Eklentide sayfayı ya da kaynağı seç, **Kuyruğa ekle** düğmesine tıkla. Sağ tıklayarak da gönderebilirsin.

Ses olarak işaretlenen kaynaklar ses biçimiyle kaydedilir. Diğerleri masaüstünde seçilen ayarları kullanır. Kalite seçimi mevcut çözünürlükler arasında bir tercihtir.

## Erişim ve gizlilik

Eklenti, tarayıcının izin verdiği HTTP ve HTTPS sayfalarında ve gömülü oynatıcılarda medya adreslerini tespit eder. Tarayıcının dahili sayfalarında çalışmaz. Ağ isteklerinin yanıt başlıklarına ve sayfadaki medya etiketlerine bakar. Tarama için çerez okumaz ve sayfanın ağ işlevlerini değiştirmez.

Her sekmenin son 24 kaynağı tarayıcı oturum belleğinde tutulur. Listeyi **Temizle** ile boşaltabilirsin. Sayfa değişince veya sekme kapanınca silinir. Tekrar tara düğmesi mevcut kaynakları yeniden gösterebilir. Gönderilen adres, sayfa başlığı, varsa kaynak site ve medya türü sadece yerel masaüstü uygulamasına iletilir. Masaüstü, indirme için ilgili medya hizmetlerine bağlanır.

Masaüstü ve eklenti 2.0 aynı yerel bağlantı noktasını (38124) kullanır. DRM korumalı içerik, üyelik gerektiren sayfalar, süresi geçmiş veya sadece oynatıcı içinde çalışan bağlantılar desteklenmeyebilir.
