from PIL import Image, ImageDraw, ImageFont
from pathlib import Path

OUT = Path(r"F:\#Dev\CommunicatorConfigurator\docs\mockups")
OUT.mkdir(parents=True, exist_ok=True)

W, H = 1100, 830
BG = "#EEF2F6"
CARD = "#FFFFFF"
BORDER = "#D9E1EA"
TEXT = "#1F2937"
MUTED = "#667085"
BLUE = "#2F80ED"
GREEN = "#1F9D63"
AMBER = "#D9822B"
RED = "#D64545"
SOFT_BLUE = "#EAF2FE"
SOFT_GREEN = "#E8F6EE"
SOFT_AMBER = "#FFF4E5"
SOFT_GRAY = "#F5F7FA"

FONT_DIR = Path(r"C:\Windows\Fonts")
F_REG = str(FONT_DIR / "segoeui.ttf")
F_BOLD = str(FONT_DIR / "segoeuib.ttf")
F_SEMI = str(FONT_DIR / "seguisb.ttf")
if not Path(F_SEMI).exists():
    F_SEMI = F_BOLD
F_MONO = str(FONT_DIR / "consola.ttf")
F_MONO_B = str(FONT_DIR / "consolab.ttf")


def font(path, size):
    return ImageFont.truetype(path, size)


def text(draw, xy, s, f, fill=TEXT, anchor="la"):
    draw.text(xy, s, font=f, fill=fill, anchor=anchor)


def tw(draw, s, f):
    b = draw.textbbox((0, 0), s, font=f)
    return b[2] - b[0]


def card(draw, xy, fill=CARD, outline=BORDER, radius=9):
    draw.rounded_rectangle(xy, radius=radius, fill=fill, outline=outline, width=1)


def pill(draw, xy, label, f, fg, bg):
    x, y, w, h = xy
    draw.rounded_rectangle((x, y, x + w, y + h), radius=h // 2, fill=bg)
    text(draw, (x + w // 2, y + h // 2), label, f, fg, "mm")


def status_dot(draw, x, y, color, r=4):
    draw.ellipse((x - r, y - r, x + r, y + r), fill=color)


def signal_bars(draw, x, y, level, max_level=31):
    # 5 bars, filled proportionally
    filled = max(1, min(5, round(level / max_level * 5)))
    for i in range(5):
        bh = 8 + i * 7
        bx = x + i * 13
        by = y + 38 - bh
        color = BLUE if i < filled else "#D7E2EE"
        draw.rounded_rectangle((bx, by, bx + 8, y + 38), radius=2, fill=color)


def header(draw, variant_title, restart=True):
    text(draw, (28, 20), "ДИАГНОСТИКА", font(F_BOLD, 12), BLUE)
    text(draw, (28, 40), "TMP DevLabs GPRS/LTE modem", font(F_BOLD, 20), TEXT)
    text(draw, (28, 68), "прошивка 02.191126  •  IP 178.163.160.134", font(F_REG, 12), MUTED)

    if restart:
        x, y, w, h = 880, 28, 190, 38
        draw.rounded_rectangle((x, y, x + w, y + h), radius=7, fill=CARD, outline="#C8D2DD")
        text(draw, (x + w // 2, y + h // 2), "Перезапуск", font(F_SEMI, 14), TEXT, "mm")

    # variant badge
    text(draw, (28, 94), variant_title, font(F_SEMI, 12), MUTED)


def status_bar(draw, message="PING — связь есть", right="3G  •  уровень 12/31  •  RSSI −100 dBm"):
    x, y, w, h = 28, 118, 1044, 38
    card(draw, (x, y, x + w, y + h), fill=CARD)
    draw.rounded_rectangle((x, y, x + 4, y + h), radius=2, fill=GREEN)
    status_dot(draw, x + 22, y + h // 2, GREEN)
    text(draw, (x + 34, y + h // 2), message, font(F_SEMI, 13), TEXT, "lm")
    text(draw, (x + w - 18, y + h // 2), right, font(F_REG, 12), MUTED, "rm")


def metric_card(draw, x, y, w, h, label, value, sub, accent=BLUE, pct=None):
    card(draw, (x, y, x + w, y + h))
    draw.rounded_rectangle((x, y, x + 4, y + h), radius=2, fill=accent)
    text(draw, (x + 18, y + 14), label, font(F_REG, 12), MUTED)
    text(draw, (x + 18, y + 34), value, font(F_BOLD, 24), TEXT)
    text(draw, (x + 18, y + 70), sub, font(F_REG, 11), MUTED)
    if pct is not None:
        bx, by, bw = x + 18, y + h - 16, w - 36
        draw.rounded_rectangle((bx, by, bx + bw, by + 5), radius=2, fill="#E7EDF4")
        draw.rounded_rectangle((bx, by, bx + int(bw * pct), by + 5), radius=2, fill=accent)


def kv_row(draw, x, y, w, label, value, value_color=TEXT, f_label=12, f_value=12, line=True):
    text(draw, (x, y), label, font(F_REG, f_label), MUTED)
    text(draw, (x + w, y), value, font(F_SEMI, f_value), value_color, "ra")
    if line:
        draw.line((x, y + 22, x + w, y + 22), fill="#EDF1F5", width=1)


def section_header(draw, x, y, w, label, color=BLUE):
    text(draw, (x, y), label, font(F_BOLD, 12), color)


def draw_variant_1():
    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)
    header(d, "Вариант 1 — карточки состояния")
    status_bar(d)

    y = 174
    gap = 14
    cw = (1044 - 3 * gap) // 4
    metric_card(d, 28, y, cw, 132, "СВЯЗЬ", "Онлайн",
                "PING OK  •  обновлено 16:16:40", GREEN, 1.0)
    metric_card(d, 28 + cw + gap, y, cw, 132, "СЕТЬ", "3G",
                "RSSI −100 dBm  •  IP 178.163.160.134", BLUE, 12 / 31)
    metric_card(d, 28 + 2 * (cw + gap), y, cw, 132, "УСТРОЙСТВО", "02.191126",
                "boot 1  •  последний сброс: software", BLUE)
    metric_card(d, 28 + 3 * (cw + gap), y, cw, 132, "ДИАГНОСТИКА", "Нет ответа",
                "DIAG не вернул данные", AMBER)

    # Left counters card
    lx, ly, lw, lh = 28, 326, 650, 448
    card(d, (lx, ly, lx + lw, ly + lh))
    text(d, (lx + 20, ly + 16), "Счётчики", font(F_BOLD, 17), TEXT)
    text(d, (lx + lw - 20, ly + 20), "RS485  •  TCP  •  watchdog", font(F_REG, 11), MUTED, "ra")

    col1 = lx + 20
    col2 = lx + 340
    y1 = ly + 56
    section_header(d, col1, y1, 300, "RS485", GREEN)
    kv_row(d, col1, y1 + 22, 280, "Принято кадров", "38")
    kv_row(d, col1, y1 + 46, 280, "Передано кадров", "177")
    kv_row(d, col1, y1 + 70, 280, "Переполнений UART", "0")
    kv_row(d, col1, y1 + 94, 280, "Отброшено кадров", "0", line=False)

    y2 = y1 + 132
    section_header(d, col1, y2, 300, "TCP", BLUE)
    kv_row(d, col1, y2 + 22, 280, "Соединений установлено", "1 115")
    kv_row(d, col1, y2 + 46, 280, "Соединений закрыто", "1 140")
    kv_row(d, col1, y2 + 70, 280, "Отброшено данных RX / TX", "0 / 0")
    kv_row(d, col1, y2 + 94, 280, "Отказов отправки", "0", line=False)

    section_header(d, col2, y1, 280, "Watchdog", AMBER)
    kv_row(d, col2, y1 + 22, 260, "Таймаут", "8 000 мс")
    kv_row(d, col2, y1 + 46, 260, "Загрузок", "1")
    kv_row(d, col2, y1 + 70, 260, "Сбросов подряд", "0")
    kv_row(d, col2, y1 + 94, 260, "Безопасный режим", "нет", line=False)

    y3 = y2 + 130
    section_header(d, col2, y3, 280, "Интенсивность", BLUE)
    kv_row(d, col2, y3 + 22, 260, "Опросов / отправок / приёмов", "16 653 / 0 / 0", line=False)
    text(d, (col2, y3 + 54), "значения в секунду", font(F_REG, 10), MUTED)

    # bottom meta strip inside counters card
    by = ly + lh - 48
    d.rounded_rectangle((lx + 20, by, lx + lw - 20, by + 30), radius=5, fill=SOFT_GRAY)
    text(d, (lx + 32, by + 15), "Последний сброс: software     •     boot 1     •     streak 0     •     safe: нет",
         font(F_REG, 11), MUTED, "lm")

    # Right connections card
    rx, ry, rw, rh = 696, 326, 376, 448
    card(d, (rx, ry, rx + rw, ry + rh))
    text(d, (rx + 20, ry + 16), "Соединения", font(F_BOLD, 17), TEXT)
    pill(d, (rx + rw - 92, ry + 14, 72, 24), "server", font(F_SEMI, 11), BLUE, SOFT_BLUE)
    text(d, (rx + 20, ry + 52), "TCP-сервер", font(F_REG, 11), MUTED)
    text(d, (rx + 20, ry + 70), "178.163.160.134", font(F_SEMI, 15), TEXT)
    text(d, (rx + 20, ry + 96), "Мост 5002   •   Setup 1001", font(F_REG, 12), MUTED)

    sx, sy = rx + 20, ry + 132
    rows = [
        ("Мост открыт", True),
        ("Setup открыт", True),
        ("Прослушивание", True),
    ]
    for i, (label, ok) in enumerate(rows):
        yy = sy + i * 28
        status_dot(d, sx + 5, yy + 7, GREEN if ok else RED)
        text(d, (sx + 18, yy), label, font(F_REG, 12), TEXT)
        text(d, (rx + rw - 20, yy), "да", font(F_SEMI, 12), GREEN, "ra")

    text(d, (rx + 20, ry + 238), "Сокеты", font(F_BOLD, 12), MUTED)
    kv_row(d, rx + 20, ry + 260, rw - 40, "bcli / scli", "0  /  1")
    kv_row(d, rx + 20, ry + 286, rw - 40, "busy", "?  (модуль не ответил)")
    kv_row(d, rx + 20, ry + 312, rw - 40, "rp  •  rs  •  rb  •  ro", "0  •  2 919  •  0  •  0")
    text(d, (rx + 20, ry + 348), "Последний ответ SERVER: 16:16:41", font(F_REG, 10), MUTED)

    text(d, (28, 800), "Данные: STATUS, COUNTERS, SERVER  •  обновление в фоне каждые 5 с", font(F_REG, 10), MUTED)
    img.save(OUT / "diagnostics-variant-1-cards.png")


def draw_variant_2():
    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)
    header(d, "Вариант 2 — таблица параметров")
    status_bar(d)

    # Left table
    lx, ly, lw, lh = 28, 168, 510, 612
    card(d, (lx, ly, lx + lw, ly + lh))
    text(d, (lx + 18, ly + 14), "Состояние и устройство", font(F_BOLD, 16), TEXT)
    text(d, (lx + lw - 18, ly + 18), "именованные параметры", font(F_REG, 10), MUTED, "ra")

    y = ly + 48
    section_header(d, lx + 18, y, lw - 36, "СОСТОЯНИЕ", GREEN)
    y += 24
    left_rows = [
        ("Связь / PING", "OK", GREEN),
        ("Режим сети", "3G", TEXT),
        ("Уровень сигнала", "12 / 31", TEXT),
        ("RSSI", "−100 dBm", TEXT),
        ("IP-адрес", "178.163.160.134", TEXT),
        ("Время работы", "22 мин 40 с (1360 с)", TEXT),
        ("Клиент", "none", TEXT),
        ("DIAG", "нет ответа", AMBER),
    ]
    for i, (label, value, color) in enumerate(left_rows):
        kv_row(d, lx + 18, y + i * 25, lw - 36, label, value, color, line=(i != len(left_rows) - 1))

    y2 = y + len(left_rows) * 25 + 14
    section_header(d, lx + 18, y2, lw - 36, "УСТРОЙСТВО", BLUE)
    y2 += 24
    dev_rows = [
        ("Модель", "TMP DevLabs GPRS/LTE modem"),
        ("Прошивка", "02.191126 (fw 2.0)"),
        ("Загрузок модема", "1"),
        ("Последний сброс", "software"),
        ("Счётчик сбросов", "streak 0  •  safe: нет"),
    ]
    for i, (label, value) in enumerate(dev_rows):
        kv_row(d, lx + 18, y2 + i * 25, lw - 36, label, value, line=(i != len(dev_rows) - 1))

    # Right table
    rx, ry, rw, rh = 558, 168, 514, 612
    card(d, (rx, ry, rx + rw, ry + rh))
    text(d, (rx + 18, ry + 14), "Счётчики и соединения", font(F_BOLD, 16), TEXT)
    text(d, (rx + rw - 18, ry + 18), "без сырых строк", font(F_REG, 10), MUTED, "ra")

    y = ry + 48
    section_header(d, rx + 18, y, rw - 36, "RS485", GREEN)
    y += 24
    rs = [("Принято / передано", "38 / 177"), ("Переполнения UART", "0"), ("Отброшено", "0")]
    for i, (label, value) in enumerate(rs):
        kv_row(d, rx + 18, y + i * 23, rw - 36, label, value, line=(i != len(rs) - 1))

    y2 = y + len(rs) * 23 + 12
    section_header(d, rx + 18, y2, rw - 36, "TCP", BLUE)
    y2 += 24
    tcp = [("Установлено / закрыто", "1 115 / 1 140"), ("Отброшено RX / TX", "0 / 0"),
           ("Отказов отправки", "0"), ("Закрытий", "1 / 1 140 / 4")]
    for i, (label, value) in enumerate(tcp):
        kv_row(d, rx + 18, y2 + i * 23, rw - 36, label, value, line=(i != len(tcp) - 1))

    y3 = y2 + len(tcp) * 23 + 12
    section_header(d, rx + 18, y3, rw - 36, "WATCHDOG", AMBER)
    y3 += 24
    wd = [("Таймаут", "8 000 мс"), ("Загрузок / streak", "1 / 0"), ("Безопасный режим", "нет")]
    for i, (label, value) in enumerate(wd):
        kv_row(d, rx + 18, y3 + i * 23, rw - 36, label, value, line=(i != len(wd) - 1))

    y4 = y3 + len(wd) * 23 + 12
    section_header(d, rx + 18, y4, rw - 36, "СОЕДИНЕНИЯ", BLUE)
    y4 += 24
    conn = [
        ("Режим / IP", "server / 178.163.160.134"),
        ("Порты bridge / setup", "5002 / 1001"),
        ("Мост / Setup / Listening", "открыт / открыт / да"),
        ("bcli / scli / busy", "0 / 1 / ?"),
        ("rp / rs / rb / ro", "0 / 2 919 / 0 / 0"),
    ]
    for i, (label, value) in enumerate(conn):
        kv_row(d, rx + 18, y4 + i * 23, rw - 36, label, value, line=(i != len(conn) - 1))

    text(d, (28, 800), "Табличный вариант: максимум параметров, подходит для инженерной диагностики", font(F_REG, 10), MUTED)
    img.save(OUT / "diagnostics-variant-2-table.png")


def draw_variant_3():
    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)
    header(d, "Вариант 3 — сводка + группы")
    status_bar(d)

    y = 174
    gap = 14
    cw = (1044 - 2 * gap) // 3
    metric_card(d, 28, y, cw, 110, "СВЯЗЬ", "Онлайн", "PING OK  •  16:16:40", GREEN, 1.0)
    metric_card(d, 28 + cw + gap, y, cw, 110, "СЕТЬ", "3G", "уровень 12/31  •  −100 dBm", BLUE, 12 / 31)
    metric_card(d, 28 + 2 * (cw + gap), y, cw, 110, "УСТРОЙСТВО", "02.191126", "boot 1  •  software", BLUE)

    # left status panel
    lx, ly, lw, lh = 28, 306, 352, 270
    card(d, (lx, ly, lx + lw, ly + lh))
    text(d, (lx + 20, ly + 16), "Состояние", font(F_BOLD, 17), TEXT)
    text(d, (lx + 20, ly + 42), "STATUS / DIAG", font(F_REG, 10), MUTED)
    y2 = ly + 68
    section_header(d, lx + 20, y2, lw - 40, "СЕТЬ И УСТРОЙСТВО", GREEN)
    y2 += 24
    rows = [
        ("Режим", "3G", TEXT),
        ("Уровень", "12 / 31", TEXT),
        ("RSSI", "−100 dBm", TEXT),
        ("IP", "178.163.160.134", TEXT),
        ("Время работы", "22 мин 40 с", TEXT),
        ("Клиент", "none", TEXT),
        ("DIAG", "нет ответа", AMBER),
    ]
    for i, (label, value, color) in enumerate(rows):
        kv_row(d, lx + 20, y2 + i * 25, lw - 40, label, value, color, line=(i != len(rows) - 1))

    # right counters
    rx, ry, rw, rh = 394, 306, 678, 270
    card(d, (rx, ry, rx + rw, ry + rh))
    text(d, (rx + 20, ry + 16), "Счётчики", font(F_BOLD, 17), TEXT)
    text(d, (rx + rw - 20, ry + 20), "значения с подписями", font(F_REG, 10), MUTED, "ra")

    col1 = rx + 20
    col2 = rx + 236
    col3 = rx + 452
    yy = ry + 54
    section_header(d, col1, yy, 200, "RS485", GREEN)
    kv_row(d, col1, yy + 22, 200, "Принято", "38")
    kv_row(d, col1, yy + 46, 200, "Передано", "177")
    kv_row(d, col1, yy + 70, 200, "Overflow / drop", "0 / 0", line=False)

    section_header(d, col2, yy, 200, "TCP", BLUE)
    kv_row(d, col2, yy + 22, 200, "Установлено", "1 115")
    kv_row(d, col2, yy + 46, 200, "Закрыто", "1 140")
    kv_row(d, col2, yy + 70, 200, "Drop RX/TX", "0 / 0", line=False)

    section_header(d, col3, yy, 190, "WATCHDOG", AMBER)
    kv_row(d, col3, yy + 22, 190, "Таймаут", "8 000 мс")
    kv_row(d, col3, yy + 46, 190, "Boot / streak", "1 / 0")
    kv_row(d, col3, yy + 70, 190, "Safe mode", "нет", line=False)

    # bottom line rate
    by = ry + rh - 54
    d.rounded_rectangle((rx + 20, by, rx + rw - 20, by + 34), radius=5, fill=SOFT_GRAY)
    text(d, (rx + 32, by + 17), "Интенсивность: 16 653 опросов/с  •  0 отправок/с  •  0 приёмов/с     sendfail 0",
         font(F_REG, 11), MUTED, "lm")

    # connections bottom
    cy = 600
    card(d, (28, cy, 28 + 1044, cy + 168))
    text(d, (48, cy + 14), "Соединения", font(F_BOLD, 16), TEXT)
    pill(d, (1020, cy + 12, 72, 24), "server", font(F_SEMI, 11), BLUE, SOFT_BLUE)
    text(d, (48, cy + 48), "178.163.160.134", font(F_SEMI, 15), TEXT)
    text(d, (48, cy + 72), "bridge 5002   •   setup 1001", font(F_REG, 12), MUTED)

    badges = [("Мост", "открыт", GREEN), ("Setup", "открыт", GREEN), ("Listening", "да", GREEN),
              ("bcli / scli", "0 / 1", TEXT), ("busy", "? (нет ответа)", AMBER)]
    bx = 300
    for label, value, color in badges:
        text(d, (bx, cy + 48), label, font(F_REG, 10), MUTED)
        text(d, (bx, cy + 64), value, font(F_SEMI, 12), color)
        bx += 142

    text(d, (48, cy + 112), "rp 0   •   rs 2 919   •   rb 0   •   ro 0   •   re —", font(F_REG, 12), TEXT)
    text(d, (48, cy + 138), "Последний SERVER: 16:16:41", font(F_REG, 10), MUTED)

    text(d, (28, 800), "Гибрид: верхняя сводка + подробные группы; рекомендуемый баланс", font(F_REG, 10), MUTED)
    img.save(OUT / "diagnostics-variant-3-hybrid.png")


if __name__ == "__main__":
    draw_variant_1()
    draw_variant_2()
    draw_variant_3()
    print("done")
