# Chart Maker Osman

Türkçe akış şeması düzenleyici. Tek dosya `.exe`, kurulum yok, Windows'ta çalışır.

## Nasıl çalıştırılır

`ChartMakerOsman.exe`'ye çift tıkla. Karşına akış şeması editörü çıkar.

## Kaynak kodu değiştirme

Bu proje açık kaynaktır (MIT Lisans). İstediğin gibi değiştirebilir, dağıtabilir, geliştirirsin.

## Derleme (gerekirse)

PowerShell'de, `ChartMaker/` klasöründe:

```
$csc="C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$srcs="Model.cs","Engine.cs","Layout.cs","Svg.cs","Board.cs","Runner.cs","App.cs"
& $csc /nologo /target:winexe /out:ChartMakerOsman.exe /optimize+ /win32icon:app.ico /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Xml.dll /reference:System.Linq.dll $srcs
```

## Dosyalar

- `App.cs` — Ana pencere, menüler, kural editörü
- `Board.cs` — Tuval, sürükle-bırak, ok çizimi, geri al/ileri al
- `Engine.cs` — Çalıştırma motoru, hesaplama, kurallar, denetim
- `Model.cs` — Şema yapısı, `.akis` dosya okuma/kaydetme
- `Layout.cs` — Hizala, dağıt, otomatik düzenle
- `Svg.cs` — SVG dışa aktarma
- `Runner.cs` — Çalıştırma penceresi

## EXE

Masaüstünde: `C:\Users\osman\Desktop\ChartMakerOsman.exe` (122 KB)

absolute potato to Sam.
