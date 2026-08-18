# 🌱 Projeto Integrado - Monitoramento de Umidade do Solo

Sistema IoT completo desenvolvido para o **Projeto Integrado** das disciplinas **SEB, LPR, DAPL e IA**, que lê um valor analógico em uma placa **STM32F103C8**, envia as leituras por USB para o computador, classifica cada medição com um modelo de **Inteligência Artificial** e exibe tudo em um **dashboard web** que atualiza sozinho, contendo leitura atual, classificação, histórico, gráfico de evolução, estatísticas e alertas de estado crítico.

![STM32](https://img.shields.io/badge/MCU-STM32F103C8-03234B?logo=stmicroelectronics&logoColor=white)
![C#](https://img.shields.io/badge/Ponte%20Serial-C%23%20%2F%20.NET-239120?logo=csharp&logoColor=white)
![Node.js](https://img.shields.io/badge/Servidor-Node.js%20%2F%20Express-339933?logo=node.js&logoColor=white)
![Python](https://img.shields.io/badge/IA-scikit--learn-F7931E?logo=scikitlearn&logoColor=white)

---

## 🎥 Vídeo de demonstração

> **Link:** _\[cole aqui o link do vídeo de demonstração no YouTube/Drive\]_

---

## 🏗 Arquitetura

O sistema é composto por quatro módulos independentes, um para cada disciplina do Projeto Integrado, que se comunicam em cadeia:

```
┌───────────────┐   USB (CDC/Serial)   ┌─────────────────────┐   HTTP + JSON   ┌──────────────────────────┐
│   STM32F103   │ ───────────────────► │    Aplicação C#     │ ──────────────► │ Servidor Node.js/Express │
│  (Aquisição)  │  frame binário 4B    │ (Ponte serial→HTTP) │   POST /api/... │        (API REST)        │
└───────────────┘                      └─────────────────────┘                 └───────────┬──────────────┘
      SEB                                        LPR                                       │ exec()
                                                                                           ▼
                                                                                ┌───────────────────────┐
                                                                                │   ia_script.py + IA   │
                                                                                │ (scikit-learn / .pkl) │
                                                                                └───────────────────────┘
                                                                                           │
                                                                                           ▼
                                                             ┌──────────────────────────────────────────┐
                                                             │  Dashboard Web (index.html + Chart.js)   │
                                                             │  consome GET /api/atual, /historico, ... │
                                                             └──────────────────────────────────────────┘
                                                                   DAPL                          IA
```

1. **STM32 (Sistemas Embarcados / SEB)**: lê o trimpot pelo ADC1 (canal 2, pino PA2) a cada ~250ms, permite ligar/desligar um "modo filtro" através de um botão (PA10) e envia cada leitura pela USB (porta COM virtual) em um pacote binário de 4 bytes;
2. **Aplicação C# (Linguagem de Programação / LPR)**: abre a porta serial (com detecção automática do STM32), decodifica o pacote, converte a leitura para percentual (0-100%), aplica um filtro de média móvel quando solicitado, monta um JSON e envia via HTTP POST para o servidor;
3. **Servidor Node.js/Express (Desenvolvimento de Aplicativos / DAPL)**: expõe uma API REST que recebe as leituras, aciona o módulo de IA para classificá-las, guarda um histórico e serve tanto a API quanto a página do dashboard;
4. **Módulo de IA (Inteligência Artificial / IA)**: script Python que carrega um modelo de árvore de decisão (`scikit-learn`), previamente treinado, e classifica cada leitura em uma de cinco categorias de umidade;
5. **Dashboard Web (Desenvolvimento de Aplicativos / DAPL)**: página HTML/JS que consulta a API a cada 2 segundos e atualiza leitura atual, classificação, histórico, gráfico de evolução, estatísticas e alerta visual.

---

## 📁 Estrutura do projeto

```
.
├── firmware/              # Projeto STM32CubeIDE (SEB) — código-fonte em firmware/Core/Src/main.c
├── csharp/                # Aplicação console em C# (LPR) — código-fonte em csharp/Program.cs
├── servidor/              # Servidor Node.js + módulo de IA em Python (DAPL + IA)
│   ├── server.js          # API REST + servidor do dashboard
│   ├── index.html         # Dashboard web (HTML/CSS/JS)
│   ├── ia_script.py       # Classificação (carrega o modelo treinado)
│   ├── treino_ia.py       # Treinamento do modelo (gera modelo_ia.pkl)
│   ├── modelo_ia.pkl      # Modelo já treinado (pronto para uso)
│   └── requirements.txt   # Dependências Python
├── package.json           # Dependências Node.js (raiz do repositório)
└── .gitignore
```

---

## 💻 Pré-requisitos

| Ferramenta                                                                | Versão sugerida | Uso                                         |
| ------------------------------------------------------------------------- | --------------- | ------------------------------------------- |
| [STM32CubeIDE](https://www.st.com/en/development-tools/stm32cubeide.html) | 1.14+           | Compilar e gravar o firmware no STM32F103C8 |
| [.NET SDK](https://dotnet.microsoft.com/)                                 | 9.0             | Rodar a aplicação C# (`csharp/`)            |
| [Node.js](https://nodejs.org/)                                            | 18+             | Rodar o servidor (`servidor/server.js`)     |
| [Python](https://www.python.org/)                                         | 3.10+           | Treinar/rodar o modelo de IA                |
| Placa **STM32F103C8 (Blue Pill)** + trimpot + botão + 2 LEDs              | —               | Hardware físico do módulo de aquisição      |

## 📌 Como executar o projeto (passo a passo)

### 1. Gravar o firmware no STM32

1. Abra a pasta `firmware/` no STM32CubeIDE.
2. Conecte a placa via ST-Link (ou bootloader USB) e compile/grave o projeto (`Run As > STM32 C/C++ Application`).
3. Conecte o STM32 ao computador via **USB** (cabo de dados, não apenas de alimentação) — ele deve aparecer como uma porta COM.

### 2. Preparar o módulo de IA (uma única vez)

```bash
cd servidor
pip install -r requirements.txt
python treino_ia.py      # gera/atualiza o arquivo modelo_ia.pkl
```

> O repositório já é entregue com um `modelo_ia.pkl` pronto; este passo só é necessário se o dataset de treinamento for alterado.

### 3. Iniciar o servidor (API + dashboard)

```bash
cd servidor
npm install     # instala o Express (definido em package.json)
node server.js
```

O servidor sobe em **http://localhost:8000**. Deixe este terminal aberto.

### 4. Iniciar a aplicação C# (ponte serial → HTTP)

Em outro terminal:

```bash
cd csharp
dotnet run
```

A aplicação tenta detectar automaticamente a porta COM do STM32. Se preferir informar manualmente:

```bash
dotnet run COM9
```

### 5. Abrir o dashboard

Acesse **http://localhost:8000** no navegador. Gire o trimpot na placa para ver a leitura, a classificação e o gráfico mudando em tempo real. Pressione o botão (PA10) para ativar/desativar o filtro de média (o LED PB6 indica o estado atual).

---

## 📡 Protocolo de comunicação USB (STM32 → C#)

Cada leitura é enviada como um pacote binário de **4 bytes**, na velocidade de **115200 bps**:

| Byte | Conteúdo | Descrição                                                              |
| ---- | -------- | ---------------------------------------------------------------------- |
| 0    | `0xFF`   | Byte de sincronismo, usado para o C# identificar o início de um pacote |
| 1    | ADC High | Byte mais significativo da leitura de 12 bits (0-4095)                 |
| 2    | ADC Low  | Byte menos significativo da leitura                                    |
| 3    | Filtro   | `0x00` (desligado) ou `0x01` (ligado)                                  |

A aplicação C# reconstrói a leitura de 12 bits com `(high << 8) | low`, valida se o resultado está entre 0 e 4095 e converte para percentual antes de enviar ao servidor.

## 🛠️ API REST (servidor Node.js)

| Método   | Rota                      | Descrição                                                                           |
| -------- | ------------------------- | ----------------------------------------------------------------------------------- |
| `GET`    | `/`                       | Serve o dashboard (`index.html`)                                                    |
| `POST`   | `/api/leitura`            | Recebe `{ valor, filtro_ativo }`, classifica com a IA e retorna o registro completo |
| `GET`    | `/api/atual`              | Retorna a leitura mais recente                                                      |
| `GET`    | `/api/historico?limite=N` | Retorna as últimas `N` leituras (padrão: 30)                                        |
| `GET`    | `/api/estatisticas`       | Retorna média, máximo, mínimo e se há alerta crítico ativo                          |
| `DELETE` | `/api/historico`          | Limpa o histórico (útil para reiniciar demonstrações)                               |

## 🤖 Modelo de Inteligência Artificial

O modelo é uma **Árvore de Decisão** (`DecisionTreeClassifier`, scikit-learn), treinada com um dataset de 25 exemplos cobrindo toda a faixa de 0% a 100%, e classifica cada leitura em uma de **cinco categorias**:

| Classe      | Faixa aproximada |
| ----------- | ---------------- |
| Seco        | 0% – 19%         |
| Pouco úmido | 20% – 39%        |
| Ideal       | 40% – 69%        |
| Muito úmido | 70% – 84%        |
| Encharcado  | 85% – 100%       |

O treinamento é feito em `treino_ia.py` e o modelo é salvo em `modelo_ia.pkl`; a classificação em tempo real é feita por `ia_script.py`, chamado pelo servidor Node.js a cada leitura recebida.

## 🧠 Decisões de implementação

- **Protocolo binário próprio entre STM32 e C#**: como o firmware roda em um microcontrolador com recursos limitados e a leitura precisa ser transmitida a cada ~250ms, optou-se por um frame binário fixo de 4 bytes (mais leve e simples de decodificar). A conversão para JSON, exigida pelo enunciado, é feita depois, na aplicação C#, antes do envio HTTP;
- **Ativação do filtro via GPIO no STM32, mas cálculo do filtro na aplicação C#**: o botão (GPIO PA10) liga/desliga a opção de filtragem diretamente no firmware, e esse estado é transmitido em todo pacote. O cálculo da média móvel é feito na aplicação C#, e não no STM32. Essa divisão de responsabilidades foi escolhida para manter o firmware simples (a placa só amostra e transmite dados brutos) e concentrar o processamento de sinal na camada intermediária, que tem mais recursos de memória/CPU disponíveis;
- **Filtro de média móvel (janela de 15 amostras)**: escolhido por ser compatível com uma variável física que varia lentamente (umidade do solo), suavizando ruídos de leitura sem atrasar demais a resposta do sistema a mudanças reais;
- **Histórico em memória (array), sem banco de dados**: como o escopo do projeto é uma demonstração/simulação, manter o histórico em memória no processo Node.js foi suficiente e simplifica a implementação. Isso implica que o histórico é perdido a cada reinício do servidor;
- **Um processo Python por classificação**: o servidor Node.js aciona `ia_script.py` como um processo externo a cada leitura recebida, em vez de manter um serviço Python residente. Essa abordagem é simples e desacopla claramente o módulo de IA do servidor, ao custo de um pequeno tempo de inicialização do interpretador Python a cada chamada;
- **Detecção automática de porta serial**: em vez de exigir que o usuário descubra manualmente qual porta COM corresponde ao STM32, a aplicação C# varre todas as portas disponíveis procurando o byte de sincronismo `0xFF` do protocolo, tornando a execução mais amigável durante a demonstração.

---

## 👥 Integrantes

- **Iury Gonçalves de Souza**
- **Caroline Maciel de Ávila Rosa**

---

Turma 34 DS — 2026  
Projeto Integrado — 2º trimestre
