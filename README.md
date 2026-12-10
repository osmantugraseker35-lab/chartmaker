# flowchartmakerots

Windows için Türkçe akış şeması düzenleyicisi. Akış çiz, adım adım çalıştır ve sonucu test et.

## Windows x64 sürümünü indir

En güncel sürümü [GitHub Actions](https://github.com/osmantugraseker35-lab/flowchartmaker/actions/workflows/windows.yml) sayfasında son başarılı çalıştırmanın **flowchartmakerots-win-x64** paketinden indir. Ana dizindeki EXE de son sürümdür. EXE .NET çalışma zamanını içerir.

## Kullanım

- Şekiller panelinde Döngü, Fonksiyon ve Pencere var; yıldız ile favori seçebilirsin. Şekle çift tıklayıp **Ne yapsın?** menüsünü aç.
- **Dosya → Şablonlar** bölümünde faktöriyel, iki arama ve beş sıralama örneği var.
- **Dosya → Test senaryoları** gerçek çıktıyı beklenen sonuçla karşılaştırır.
- Tuvali kaydırmak için boş alanda sol tuşla sürükle. Birden fazla şekil seçmek için **Ctrl** ile boş alanda sürükle.
- **Dosya → EXE olarak aktar** açık şemayı bağımsız Windows uygulaması olarak kaydeder.
- **Dosya → Şema aç / içe aktar** `.akis`, `.json`, `.drawio` (draw.io / diagrams.net) ve `.fprg` (Flowgorithm) dosyalarını açar. **Dosya** menüsündeki **JSON**, **draw.io** ve **Flowgorithm (.fprg) olarak aktar** komutları şemayı bu biçimlerde kaydeder.
- Flowgorithm dosyalarındaki tam sayı (Integer) ve mantıksal (Boolean) değişkenler, diziler, kullanıcı fonksiyonları, `for` / `while` / `do` döngüleri ve `sqrt`, `len`, `ToFixed`, `Char`, `ToString` gibi hazır fonksiyonlar çalışır. Kendini çağıran (özyinelemeli) fonksiyonlar desteklenmez.

## Kaynaktan derleme

Windows'ta .NET 10 SDK ile:

```powershell
dotnet publish flowchartmakerots.csproj -c Release
```

Çıktı: `bin/Release/net10.0-windows/win-x64/publish/flowchartmakerots.exe`.

## Lisans

Bu sürüm [Chart Maker Osman Ücretsiz Dağıtım Lisansı](LICENSE) koşullarıyla yayımlanır. Uygulamayı ve değiştirdiğin sürümleri ücretsiz paylaşabilirsin. Satış, ücretli indirme ve ücretli paket içinde dağıtım yasaktır. Daha önce MIT ile yayımlanan sürümler kendi lisans koşullarını korur.

`work` klasöründeki eski `.akis` dosyaları geriye dönük uyumluluk örnekleridir.

