# signals-generator-app

Приложение WPF (`SignalGenerator.App`) для генерации, фильтрации, преобразования и анализа сигналов (.NET Framework 4.8, ScottPlot.WPF 5.1.59).

## Связанные репозитории

Приложение использует библиотеку из репозитория:
https://github.com/AlimuradovaZarema/signals-core

Оба репозитория клонируются в один родительский каталог рядом друг с другом:
```
D:\<рабочий каталог>\
├── signals-core\
└── signals-generator-app\
```
Решение `SignalGenerator.sln` ссылается на проект библиотеки по относительному пути `..\signals-core\SignalProcessing.Core\SignalProcessing.Core.csproj`, поэтому имена каталогов и их взаимное расположение изменять нельзя.
