# Communicator configurator

# English

## What is it?
This is an application for reading and changing the configuration of GPRS modems of our own design.

.Net version 10 is used.

The GPRS modem creates a service TCP server on port 1001. The application allows you to connect to this port and read service data: signal level, network mode, mobile network connection parameters, RS 485 interface parameters.
The application has a minimalist user interface and supports language change.

## Protocol

The device exchange protocol is described in [docs/PROTOCOL.md](docs/PROTOCOL.md).
Text diagnostics commands for firmware 3.0+ are listed in [docs/COMMANDS_1001.md](docs/COMMANDS_1001.md).

# Русский

## Что это?
Это приложение для чтения и изменения конфигурации GPRS-модемов собственной разработки.

Используется .Net версии 10.
GPRS модем создаёт служебный TCP  сервер на порту 1001. Приложение позволяет подключиться к этому порту и прочитать служебные данные: уровень сигнала, режим сети, параметры подключения к мобильной сети, параметры интерфейса RS 485.
Приложение имеет минималистический  пользовательский интерфейс, поддерживает смену языка.

## Протокол

Описание протокола обмена с устройством: [docs/PROTOCOL.md](docs/PROTOCOL.md).
Текстовые диагностические команды для прошивки 3.0+: [docs/COMMANDS_1001.md](docs/COMMANDS_1001.md).
