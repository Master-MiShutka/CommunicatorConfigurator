namespace TMP.Work.CommunicatorPSDTU.Common.Model;

using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>
/// Подробные описания метрик диагностики для всплывающих подсказок.
/// Ключ — русская подпись строки; для каждого языка хранится свой текст.
/// </summary>
internal static class DiagnosticHints
{
    private readonly record struct HintText(string Russian, string English, string Belarusian);

    private static readonly Dictionary<string, HintText> Hints = new(StringComparer.Ordinal)
    {
        ["Связь / PING"] = new(
            "Результат последней проверки текстового канала: связь есть, выполняется проверка PING или связь потеряна. Задержки и ошибки PING показывают состояние канала 1001.",
            "Result of the last text-channel check: connected, PING in progress, or connection lost.",
            "Вынік апошняй праверкі тэкставага канала: сувязь ёсць, выконваецца праверка PING або сувязь страчана."),
        ["Режим сети"] = new(
            "Текущая сотовая сеть (2G/3G/4G), в которой зарегистрирован модем. Значение берётся из STATUS, DIAG или ответа на запрос уровня сигнала.",
            "Current cellular network (2G/3G/4G) where the modem is registered. Taken from STATUS, DIAG or the signal-level response.",
            "Бягучая сотавая сетка (2G/3G/4G), у якой зарэгістраваны мадэм. Значэнне бярэцца з STATUS, DIAG або адказу на запыт узроўню сігналу."),
        ["Уровень сигнала"] = new(
            "Уровень сигнала в условных единицах, обычно 0…31: чем больше, тем лучше. Может обновляться фоновым опросом; для CSQ и dBm смотрите соседние строки.",
            "Signal level in relative units, usually 0…31: higher is better. May be refreshed by the background poll; see CSQ and dBm in the neighbouring rows.",
            "Узровень сігналу ва ўмоўных адзінках, звычайна 0…31: чым больш, тым лепш. Можа абнаўляцца фонавым апытаннем; для CSQ і dBm глядзіце суседнія радкі."),
        ["RSSI"] = new(
            "Уровень сигнала в dBm: чем ближе к нулю, тем лучше. Например, −70 dBm лучше, чем −95 dBm.",
            "Signal strength in dBm: closer to zero is better. For example, −70 dBm is better than −95 dBm.",
            "Узровень сігналу ў dBm: чым бліжэй да нуля, тым лепш. Напрыклад, −70 dBm лепш, чым −95 dBm."),
        ["IP-адрес"] = new(
            "IP-адрес PDP-контекста модема. Значение none означает, что PDP не активен и адреса нет.",
            "IP address of the modem PDP context. none means PDP is not active and there is no address.",
            "IP-адрас PDP-кантэксту мадэма. Значэнне none азначае, што PDP не актыўны і адраса няма."),
        ["Время работы"] = new(
            "Время с момента включения платы (uptime МК): часы, минуты, секунды; в скобках исходное значение в секундах.",
            "Time since the board was powered on (MCU uptime): hours, minutes, seconds; the original value in seconds is shown in parentheses.",
            "Час з моманту ўключэння платы (uptime МК): гадзіны, хвіліны, секунды; у дужках зыходнае значэнне ў секундах."),
        ["Клиент"] = new(
            "Значение поля client из STATUS: none или сведения об активном TCP-клиенте. Наличие клиента влияет на профилактические действия прошивки.",
            "client field from STATUS: none or information about the active TCP client. The presence of a client affects the firmware prophylaxis policy.",
            "Значэнне поля client з STATUS: none або звесткі пра актыўнага TCP-кліента. Наяўнасць кліента ўплывае на прафілактычныя дзеянні прашыўкі."),
        ["DIAG"] = new(
            "Результат последнего запроса DIAG: OK — ответ получен, нет данных — запрос ещё не выполнялся, нет ответа — устройство не ответило.",
            "Result of the last DIAG request: OK — a response was received, no data — the request has not run yet, no response — the device did not reply.",
            "Вынік апошняга запыту DIAG: OK — адказ атрыманы, няма даных — запыт яшчэ не выконваўся, няма адказу — прылада не адказала."),
        ["Модель"] = new(
            "Название устройства из ответа на запрос идентификации (0x11). Например, TMP DevLabs GPRS/LTE modem.",
            "Device name from the identification response (0x11). For example, TMP DevLabs GPRS/LTE modem.",
            "Назва прылады з адказу на запыт ідэнтыфікацыі (0x11). Напрыклад, TMP DevLabs GPRS/LTE modem."),
        ["Прошивка"] = new(
            "Версия и дата прошивки контроллера из ответа 0x11. Дата входит в строку идентификации после версии и записывается как ДДММГГ.",
            "Firmware version and date from the 0x11 response. The date follows the version in the identification string and is encoded as DDMMYY.",
            "Версія і дата прашыўкі кантролера з адказу 0x11. Дата ідзе ў радку ідэнтыфікацыі пасля версіі і запісваецца як ДДММГГ."),
        ["Последний сброс"] = new(
            "Причина последнего сброса МК из COUNTERS: power-on, hardware, watchdog, software и т.п.",
            "Reason for the last MCU reset from COUNTERS: power-on, hardware, watchdog, software, etc.",
            "Прычына апошняга скіду МК з COUNTERS: power-on, hardware, watchdog, software і г.д."),
        ["Состояние модема"] = new(
            "Состояние автомата инициализации модема: boot, probe, sync, sim, register, dial, listen, ready, recover.",
            "Modem initialization state machine: boot, probe, sync, sim, register, dial, listen, ready, recover.",
            "Стан аўтамата ініцыялізацыі мадэма: boot, probe, sync, sim, register, dial, listen, ready, recover."),
        ["Регистрация"] = new(
            "1 — модем зарегистрирован в сотовой сети, 0 — не зарегистрирован.",
            "1 — the modem is registered in the cellular network, 0 — not registered.",
            "1 — мадэм зарэгістраваны ў сотавай сетцы, 0 — не зарэгістраваны."),
        ["Качество сигнала (CSQ)"] = new(
            "Индекс качества сигнала CSQ: 0…31, больше — лучше; 99 — значение недоступно или не определено.",
            "Signal quality index (CSQ): 0…31, higher is better; 99 means the value is unavailable or unknown.",
            "Індэкс якасці сігналу CSQ: 0…31, чым больш, тым лепш; 99 — значэнне недаступнае або не вызначана."),
        ["Загрузок модема"] = new(
            "Сколько раз модуль включался или перезапускался с момента запуска МК.",
            "How many times the modem has been powered on or restarted since the MCU started.",
            "Колькі разоў мадэм уключаўся або перазапускаўся з моманту запуску МК."),
        ["Активаций PDP"] = new(
            "Сколько раз успешно активировался PDP-контекст, то есть модем получал IP-адрес.",
            "How many times the PDP context was activated successfully, i.e. the modem obtained an IP address.",
            "Колькі разоў паспяхова актываваўся PDP-кантэкст, гэта значыць мадэм атрымаў IP-адрас."),
        ["Потерь PDP"] = new(
            "Сколько раз PDP-контекст был потерян (модем потерял IP-адрес или регистрацию данных).",
            "How many times the PDP context was lost (the modem lost its IP address or data registration).",
            "Колькі разоў PDP-кантэкст быў страчаны (мадэм страціў IP-адрас або рэгістрацыю даных)."),
        ["Потерь регистрации"] = new(
            "Сколько раз модем терял регистрацию в сотовой сети. Это второе поле reg в строке DIAG.",
            "How many times the modem lost cellular registration. This is the second reg field in the DIAG line.",
            "Колькі разоў мадэм губляў рэгістрацыю ў сотавай сетцы. Гэта другое поле reg у радку DIAG."),
        ["Сокетов открыто / закрыто"] = new(
            "Счётчики открытых и закрытых TCP-сокетов модуля с момента запуска МК.",
            "Counters of TCP sockets opened and closed by the modem since the MCU started.",
            "Лічыльнікі адкрытых і зачыненых TCP-сокетаў мадэма з моманту запуску МК."),
        ["AT: таймауты / ошибки (накоплено с загрузки)"] = new(
            "Накопленные с момента загрузки МК счётчики AT-команд: таймауты (модуль не ответил за отведённое время) / ошибки (ответ ERROR, CME, CMS и т.п.). Включают штатные повторы при запуске и восстановлении модуля; при подключении приложения не обнуляются.",
            "Counters accumulated since MCU boot for AT commands: timeouts (no response within the timeout) / errors (ERROR, CME, CMS, etc.). They include normal retries during modem boot and recovery and are not reset when the app connects.",
            "Накопленыя з моманту загрузкі МК лічыльнікі AT-каманд: таймаўты (модуль не адказаў за адведзены час) / памылкі (адказ ERROR, CME, CMS і г.д.). Уключаюць штатныя паўторы пры запуску і аднаўленні модуля; пры падключэнні праграмы не абнуляюцца."),
        ["Уведомлений recv"] = new(
            "Сколько раз модуль присылал уведомление +MIPURC: recv о наличии входящих данных.",
            "How many times the modem sent a +MIPURC: recv notification about incoming data.",
            "Колькі разоў мадэм прысылаў апавяшчэнне +MIPURC: recv пра наяўнасць уваходных даных."),
        ["Чтений с данными"] = new(
            "Сколько раз чтение из сокета модуля вернуло непустые данные.",
            "How many socket reads returned non-empty data.",
            "Колькі разоў чытанне з сокета мадэма вярнула непустыя даныя."),
        ["Байт от модуля"] = new(
            "Суммарный объём данных в байтах, принятых от модуля через сокеты.",
            "Total bytes received from the modem through sockets.",
            "Агульны аб'ём даных у байтах, прынятых ад мадэма праз сокеты."),
        ["PING: успешно / отказ"] = new(
            "Счётчики проверок доступности (keepalive PING): успешных / неуспешных.",
            "Connectivity check counters (keepalive PING): successful / failed.",
            "Лічыльнікі праверак даступнасці (keepalive PING): паспяховых / няўдалых."),
        ["NAT: успешно / отказ"] = new(
            "Счётчики само-подключений для обновления NAT-трансляции оператора: успешных / неуспешных.",
            "Self-connect counters for refreshing the operator NAT mapping: successful / failed.",
            "Лічыльнікі сама-падлучэнняў для абнаўлення NAT-трансляцыі аператара: паспяховых / няўдалых."),
        ["Слушатели подтверждены"] = new(
            "1 — модуль подтвердил, что TCP-серверы на портах 1001/5002 слушают; 0 — подтверждения нет.",
            "1 — the modem confirmed that TCP servers on ports 1001/5002 are listening; 0 — no confirmation.",
            "1 — мадэм пацвердзіў, што TCP-серверы на партах 1001/5002 слухаюць; 0 — пацверджання няма."),
        ["Принято кадров"] = new(
            "Счётчик кадров, принятых из шины RS485. Это кадры, а не байты.",
            "Number of frames received from the RS485 bus. Frames, not bytes.",
            "Лічыльнік кадраў, прынятых з шыны RS485. Гэта кадры, а не байты."),
        ["Передано кадров"] = new(
            "Счётчик кадров, переданных в шину RS485.",
            "Number of frames sent to the RS485 bus.",
            "Лічыльнік кадраў, перададзеных у шыну RS485."),
        ["Вызовов отправки"] = new(
            "Сколько раз прошивка вызывала отправку кадра в RS485, включая повторные и неудачные попытки.",
            "How many times the firmware called a frame send to RS485, including retries and failed attempts.",
            "Колькі разоў прашыўка выклікала адпраўку кадра ў RS485, уключаючы паўторныя і няўдалыя спробы."),
        ["Переполнений UART"] = new(
            "Сколько раз переполнялось приёмное кольцо UART: часть байтов терялась из-за нехватки места.",
            "How many times the UART receive ring overflowed: some bytes were lost because there was no space.",
            "Колькі разоў перапаўнялася прыёмнае кольца UART: частка байтаў гублялася з-за недахопу месца."),
        ["Отброшено кадров"] = new(
            "Сколько принятых кадров RS485 было отброшено, например из-за отсутствия свободного буфера или клиента.",
            "How many received RS485 frames were dropped, for example because no free buffer or client was available.",
            "Колькі прынятых кадраў RS485 было адкінута, напрыклад з-за адсутнасці свабоднага буфера або кліента."),
        ["Установлено соединений"] = new(
            "Сколько TCP-соединений было установлено на портах 1001/5002 с момента запуска МК.",
            "How many TCP connections were established on ports 1001/5002 since the MCU started.",
            "Колькі TCP-злучэнняў было ўстаноўлена на партах 1001/5002 з моманту запуску МК."),
        ["Закрыто соединений"] = new(
            "Сколько TCP-соединений закрыто. Сумма активных и закрытых примерно равна числу установленных.",
            "How many TCP connections were closed. Active plus closed is approximately the number established.",
            "Колькі TCP-злучэнняў зачынена. Сума актыўных і зачыненых прыкладна роўная ліку ўстаноўленых."),
        ["Отброшено данных RX / TX"] = new(
            "Сколько байтов данных, принятых от TCP-клиентов или предназначенных для отправки, отброшено из-за переполнения очередей.",
            "How many data bytes received from TCP clients or queued for sending were dropped because queues overflowed.",
            "Колькі байтаў даных, прынятых ад TCP-кліентаў або прызначаных для адпраўкі, было адкінута з-за перапаўнення чэргаў."),
        ["Отказов отправки"] = new(
            "Сколько раз не удалось отправить данные в TCP-сокет или модуль (send fail).",
            "How many times sending data to a TCP socket or the modem failed (send fail).",
            "Колькі разоў не ўдалося адправіць даныя ў TCP-сокет або мадэм (send fail)."),
        ["Закрытий: простой / клиент ушёл / завис"] = new(
            "Причины закрытия TCP-соединений: простой — соединение закрыто по таймауту, не передав данных; клиент ушёл — обычное закрытие клиентом; завис — по соединению был обмен, но оно перестало отвечать и было закрыто по таймауту. Аварийным признаком является рост третьего счётчика.",
            "Reasons for closing TCP connections: idle — closed by timeout without transferring data; client left — normal close initiated by the client; stuck — the connection had exchanged data but stopped responding and was closed by timeout. Growth of the third counter is the anomaly.",
            "Прычыны закрыцця TCP-злучэнняў: прастой — злучэнне зачынена па таймаўце, не перадаўшы даных; кліент сышоў — звычайнае закрыццё кліентам; завіс — па злучэнні быў абмен, але яно перастала адказваць і было зачынена па таймаўце. Аварыйнай прыкметай з'яўляецца рост трэцяга лічыльніка."),
        ["Байт принято / передано"] = new(
            "Суммарно принято / передано байтов через TCP-соединения.",
            "Total TCP bytes received / sent.",
            "Усяго прынята / перададзена байтаў праз TCP-злучэнні."),
        ["Активных клиентов"] = new(
            "Сколько TCP-клиентов (мост или служебный канал) активно в данный момент.",
            "How many TCP clients (bridge or setup channel) are active right now.",
            "Колькі TCP-кліентаў (мост або службовы канал) актыўна ў дадзены момант."),
        ["Байт в очереди"] = new(
            "Сколько байтов ожидает отправки в очереди TCP.",
            "How many bytes are waiting to be sent in the TCP queue.",
            "Колькі байтаў чакае адпраўкі ў чарзе TCP."),
        ["Таймаут"] = new(
            "Период сторожевого таймера МК. Если задачи не сбрасывают его вовремя, плата перезагружается.",
            "MCU watchdog timeout period. If the tasks do not refresh it in time, the board reboots.",
            "Перыяд вартавога таймера МК. Калі задачы не скідваюць яго ў час, плата перазагружаецца."),
        ["Загрузок"] = new(
            "Сколько раз плата перезагружалась (счётчик загрузок МК).",
            "How many times the board has rebooted (MCU boot counter).",
            "Колькі разоў плата перазагружалася (лічыльнік загрузак МК)."),
        ["Сбросов подряд"] = new(
            "Сколько сбросов по сторожевому таймеру произошло подряд без нормальной работы.",
            "How many watchdog resets occurred in a row without normal operation.",
            "Колькі скідаў па вартавым таймеры адбылося запар без нармальнай працы."),
        ["Безопасный режим"] = new(
            "1 — плата в безопасном режиме после частых сбросов или ошибок, 0 — обычный режим.",
            "1 — the board is in safe mode after frequent resets or errors, 0 — normal mode.",
            "1 — плата ў бяспечным рэжыме пасля частых скідаў або памылак, 0 — звычайны рэжым."),
        ["Опросов / отправок / приёмов, в секунду"] = new(
            "Интенсивность главного цикла за последнее окно: опросов, отправок и приёмов в секунду.",
            "Main-loop intensity over the last window: polls, sends and receives per second.",
            "Інтэнсіўнасць галоўнага цыкла за апошняе акно: апытанняў, адправак і прыёмаў у секунду."),
        ["RS485: принято / передано"] = new(
            "Байты, принятые и переданные линией RS485 (счётчики UART).",
            "Bytes received and sent on the RS485 line (UART counters).",
            "Байты, прынятыя і перададзеныя лініяй RS485 (лічыльнікі UART)."),
        ["RS485: ошибки кадра / переполнения"] = new(
            "Ошибки кадрирования / переполнения приёмного буфера UART на линии RS485.",
            "Framing errors / receive-buffer overruns of the RS485 UART.",
            "Памылкі кадравання / перапаўнення прыёмнага буфера UART на лініі RS485."),
        ["Модем: принято / передано"] = new(
            "Байты, принятые и переданные линией UART модема.",
            "Bytes received and sent on the modem UART line.",
            "Байты, прынятыя і перададзеныя лініяй UART мадэма."),
        ["Модем: ошибки кадра / переполнения"] = new(
            "Ошибки кадрирования / переполнения приёмного буфера UART модема.",
            "Framing errors / receive-buffer overruns of the modem UART.",
            "Памылкі кадравання / перапаўнення прыёмнага буфера UART мадэма."),
        ["Режим сервера"] = new(
            "Режим TCP: server — устройство слушает порты и принимает подключения; client — само подключается к внешнему серверу.",
            "TCP mode: server — the device listens for incoming connections; client — it connects to an external server.",
            "Рэжым TCP: server — прылада слухае парты і прымае падключэнні; client — сама падключаецца да знешняга сервера."),
        ["Порт моста"] = new(
            "TCP-порт прозрачного моста RS485↔TCP (по умолчанию 5002).",
            "TCP port of the transparent RS485↔TCP bridge (default 5002).",
            "TCP-порт празрыстага моста RS485↔TCP (па змаўчанні 5002)."),
        ["Порт настройки"] = new(
            "TCP-порт служебного канала настройки и диагностики (по умолчанию 1001).",
            "TCP port of the setup and diagnostics service channel (default 1001).",
            "TCP-порт службовага канала налады і дыягностыкі (па змаўчанні 1001)."),
        ["Мост открыт"] = new(
            "1 — сокет моста открыт и может передавать данные; 0 — закрыт.",
            "1 — the bridge socket is open and can transfer data; 0 — closed.",
            "1 — сокет моста адкрыты і можа перадаваць даныя; 0 — зачынены."),
        ["Setup открыт"] = new(
            "1 — служебный сокет настройки и диагностики открыт; 0 — закрыт.",
            "1 — the setup/diagnostics socket is open; 0 — closed.",
            "1 — службовы сокет налады і дыягностыкі адкрыты; 0 — зачынены."),
        ["Прослушивание"] = new(
            "1 — модуль в состоянии ready и слушает входящие подключения.",
            "1 — the modem is in the ready state and listens for incoming connections.",
            "1 — мадэм у стане ready і слухае ўваходныя падключэнні."),
        ["Сокеты моста (bcli)"] = new(
            "Слоты TCP-моста, которые модуль выделил под мост: не более двух; 0 — слот свободен.",
            "Bridge TCP slots assigned by the modem: up to two; 0 means the slot is free.",
            "Слоты TCP-моста, якія мадэм выдзеліў пад мост: не больш за два; 0 — слот свабодны."),
        ["Сокет настройки (scli)"] = new(
            "Слот TCP-соединения служебного канала настройки: 0 — активного соединения нет.",
            "TCP slot of the setup service channel: 0 means there is no active connection.",
            "Слот TCP-злучэння службовага канала налады: 0 — актыўнага злучэння няма."),
        ["Занятые сокеты (busy)"] = new(
            "Сокеты, занятые модулем по данным +MIPSTATE: - — данных нет, ? — модуль не ответил.",
            "Sockets occupied according to +MIPSTATE: - — no data, ? — the modem did not respond.",
            "Сокеты, занятыя мадэмам па даных +MIPSTATE: - — даных няма, ? — мадэм не адказаў."),
        ["rp / rs / rb / ro / re"] = new(
            "Диагностика чтения служебного сокета: rp — чтение в полёте (1/0), rs — отправлено команд чтения, rb — отклонено из-за занятости, ro — вернуло данные, re — вернуло пусто.",
            "Setup-socket read diagnostics: rp — read in flight (1/0), rs — read commands sent, rb — rejected because the channel was busy, ro — returned data, re — returned empty.",
            "Дыягностыка чытання службовага сокета: rp — чытанне ў палёце (1/0), rs — адпраўлена каманд чытання, rb — адхілена з-за занятасці, ro — вярнула даныя, re — вярнула пуста."),
        ["Стадия"] = new(
            "Последняя пройденная метка главного цикла (1…5).",
            "Last passed main-loop stage marker (1…5).",
            "Апошняя пройдзеная метка галоўнага цыкла (1…5)."),
        ["Шагов цикла"] = new(
            "Сколько шагов главного цикла прошло с момента запуска МК.",
            "How many main-loop steps have passed since the MCU started.",
            "Колькі крокаў галоўнага цыкла прайшло з моманту запуску МК."),
        ["Возраст метки"] = new(
            "Сколько миллисекунд прошло с последнего обновления метки цикла. Если значение растёт, цикл завис или занят.",
            "Milliseconds since the loop marker was last updated. If the value grows, the loop is stuck or busy.",
            "Колькі мілісекунд прайшло з апошняга абнаўлення меткі цыкла. Калі значэнне расце, цыкл завіс або заняты."),
        ["Застревание"] = new(
            "Номер стадии, на которой главный цикл задерживался дольше 8 секунд; 0 — не застревал.",
            "Stage number where the main loop was delayed for more than 8 seconds; 0 — never stuck.",
            "Нумар стадыі, на якой галоўны цыкл затрымліваўся даўжэй за 8 секунд; 0 — не завісаў."),
        ["Источник сброса"] = new(
            "Источник последнего программного сброса: 0 — нет, 1 — команда, 2 — кнопка.",
            "Source of the last software reset: 0 — none, 1 — command, 2 — button.",
            "Крыніца апошняга праграмнага скіду: 0 — няма, 1 — каманда, 2 — кнопка."),
        ["Чтений setup"] = new(
            "Сколько раз служебный слот запрашивал чтение данных (sred).",
            "How many times the setup slot requested a data read (sred).",
            "Колькі разоў службовы слот запытваў чытанне даных (sred)."),
        ["Доставлено в setup"] = new(
            "Сколько байтов данных доставлено в служебный канал настройки (srx).",
            "How many data bytes were delivered to the setup channel (srx).",
            "Колькі байтаў даных дастаўлена ў службовы канал налады (srx)."),
        ["Без привязки"] = new(
            "Сколько байтов пришло от модуля без привязки к каналу или слоту (unb). Рост счётчика означает потерю адресации.",
            "How many bytes arrived from the modem without binding to a channel or slot (unb). Growth means lost addressing.",
            "Колькі байтаў прыйшло ад мадэма без прывязкі да канала або слоту (unb). Рост лічыльніка азначае страту адрасацыі."),
        ["Пустых чтений"] = new(
            "Сколько раз модуль вернул пустое окно +MIPRD (emp): чтение выполнялось, но данных не было.",
            "How many times the modem returned an empty +MIPRD window (emp): the read executed but there was no data.",
            "Колькі разоў мадэм вярнуў пустое акно +MIPRD (emp): чытанне выконвалася, але даных не было."),
        ["Таймаутов чтения"] = new(
            "Сколько наших чтений завершилось по таймауту (rto).",
            "How many of our reads timed out (rto).",
            "Колькі нашых чытанняў завяршылася па таймаўце (rto)."),
        ["Сейчас"] = new(
            "Текущая глубина стека от вершины до указателя SP, в байтах.",
            "Current stack depth from the top to the SP pointer, in bytes.",
            "Бягучая глыбіня стэка ад вяршыні да ўказальніка SP, у байтах."),
        ["Пик"] = new(
            "Максимальный расход стека, зафиксированный пробой за всё время работы, в байтах.",
            "Peak stack usage recorded by the stack probe during the entire run, in bytes.",
            "Максімальны расход стэка, зафіксаваны пробай за ўвесь час працы, у байтах."),
        ["Всего"] = new(
            "Полный размер контролируемой области стека (StackProbe), в байтах. Запас равен «Всего минус Пик».",
            "Total size of the monitored stack area (StackProbe), in bytes. The headroom is Total minus Peak.",
            "Поўны памер кантралюемай вобласці стэка (StackProbe), у байтах. Запас роўны «Усяго мінус Пік»."),
    };

    public static string Get(string name)
    {
        if (Hints.TryGetValue(name, out HintText hint) == false)
        {
            return DiagnosticText.Translate("Описание для этой метрики пока не добавлено.");
        }

        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
        {
            "be" => hint.Belarusian,
            "en" => hint.English,
            _ => hint.Russian,
        };
    }
}
