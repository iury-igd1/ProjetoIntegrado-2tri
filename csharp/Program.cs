// Módulo de Comunicação com Servidor (LPR)
// Protocolo esperado vindo do STM32: 4 bytes por pacote -> [0xFF][ADC_HIGH][ADC_LOW][FILTRO]

using System;
using System.Collections.Generic;   // Permite trabalhar com listas, usadas para o filtro
using System.IO.Ports;              // Permite abrir e ler a porta serial criada pelo USB CDC
using System.Net.Http;              // Permite fazer requisições HTTP para a API do Node.js
using System.Text;                  // Permite montar o conteúdo JSON da requisição HTTP
using System.Threading;             // Permite usar Thread.Sleep para não sobrecarregar a CPU

namespace servidor_c {
    class Program {
        const int TAMANHO_FILTRO = 15; // Quantidade de amostras usadas no filtro de média
        static List<double> historicoFiltro = new List<double>(); // Histórico das últimas leituras realizadas
        
        static void Main(string[] args) {
            string? portaSerial = null; // Detecta a porta COM usada automaticamente
            string urlApi = "http://localhost:8000/api/leitura"; // Endpoint que recebe as leituras

            if (args.Length > 0) { // Permite informar a porta usada via argumentos no comando (ex.: 'dotnet run COM3')
                portaSerial = args[0]; // Primeiro argumento: nome da porta
            }
            if (args.Length > 1) {
                urlApi = args[1]; // Segundo argumento: URL da API
            }

            SerialPort? portaAtiva = null; // Variável que guarda o objeto da porta serial correta

            if (portaSerial == null) { // Se nenhuma porta for informada pelo comando, tenta encontrar automaticamente
                Console.WriteLine("Nenhuma porta informada, procurando o STM32...\n");
                
                portaAtiva = DetectarPortaStm32(); // Busca em todas as portas pela que usa o protocolo do sistema

                if (portaAtiva == null) { // Nenhuma porta respondeu com o protocolo esperado
                    Console.WriteLine("\n[ERRO] Não foi possível encontrar o STM32 em nenhuma porta serial.");
                    Console.WriteLine("Verifique se a placa está ligada e o USB conectado, e tente de novo.");
                    Console.WriteLine("Se preferir, informe a porta manualmente: dotnet run COM9");
                    return;
                }
                
                portaSerial = portaAtiva.PortName; // Pega o nome em formato de texto de dentro do objeto encontrado (ex.: 'COM3')
            }

            Console.WriteLine("Porta Serial: " + portaSerial);
            Console.WriteLine("Endpoint API: " + urlApi + "\n");

            HttpClient http = new HttpClient(); // Cliente HTTP para todas as requisições POST enviadas ao Node.js

            if (portaAtiva == null) { // Se a porta não foi auto-detectada, abrimos ela agora
                portaAtiva = new SerialPort(portaSerial, 115200); // Cria o objeto de porta serial com baud rate 115200
                portaAtiva.ReadTimeout = 5000; // Tempo máximo de espera por novos dados
                portaAtiva.DtrEnable = true; // Habilita o sinal DTR
                portaAtiva.RtsEnable = true; // Habilita o sinal RTS

                try {
                    portaAtiva.Open(); // Tenta abrir a porta serial informada manualmente
                } 
                catch (Exception ex) { // Caso a porta não exista ou esteja em uso por outro programa
                    Console.WriteLine("[ERRO] Não foi possível abrir a porta " + portaSerial + ": " + ex.Message);
                    return;
                }
            } 
            else {
                portaAtiva.ReadTimeout = 5000; // Se foi auto-detectada, só ajustamos o timeout dela para o modo de leitura normal
            }

            Console.WriteLine("Porta " + portaSerial + " aberta. Aguardando transmissão hexadecimal...\n");
            
            RodarModoReal(portaAtiva, http, urlApi); // Entra no loop principal
        }

        // Varre todas as portas seriais procurando o frame de sincronismo do protocolo: 0xFF seguido de 3 bytes de dados
        // Retorna o objeto SerialPort já aberto na porta correta, ou null se nenhuma for encontrada
        static SerialPort? DetectarPortaStm32() {
            string[] portasDisponiveis = SerialPort.GetPortNames(); // Lista os nomes de todas as portas COM conhecidas

            if (portasDisponiveis.Length == 0) { // Caso não haja nenhuma porta disponível para testar
                Console.WriteLine("Nenhuma porta serial foi encontrada no sistema.");
                return null;
            }

            Console.WriteLine("Portas encontradas: " + string.Join(", ", portasDisponiveis));

            foreach (string nomePorta in portasDisponiveis) { // Testa cada porta encontrada, uma de cada vez
                Console.WriteLine("Testando " + nomePorta + "...");
                SerialPort portaTeste;

                try {
                    portaTeste = new SerialPort(nomePorta, 115200); // Tenta criar/abrir a porta com o mesmo baud rate usado pelo STM
                    portaTeste.ReadTimeout = 500; // Timeout rápido para não travar na detecção
                    portaTeste.DtrEnable = true;
                    portaTeste.RtsEnable = true;
                    portaTeste.Open();
                }
                catch (Exception) { // Porta ocupada por outro programa ou inexistente
                    continue; 
                }

                bool encontrado = false;
                
                portaTeste.DiscardInBuffer(); // Limpa possíveis lixos no buffer antes de testar

                // Tenta até 20 vezes encontrar o byte de sincronismo (0xFF) seguido de um pacote válido
                for (int tentativa = 0; tentativa < 20 && !encontrado; tentativa++) {
                    try {
                        int b = portaTeste.ReadByte(); // Tenta ler um byte. Se não tiver nada, dá TimeoutException e tenta de novo
                        
                        if (b == 0xFF) { // Tenta achar o byte de sincronia (0xFF)
                            // Se achou, o ReadByte vai esperar os próximos chegarem (respeitando o timeout)
                            int high = portaTeste.ReadByte();
                            int low = portaTeste.ReadByte();
                            int filtro = portaTeste.ReadByte();

                            int leitura = (high << 8) | low; // Remonta a leitura 16 bits do ADC
                            
                            if (leitura >= 0 && leitura <= 4095) { // Valida se o valor reconstruído faz sentido (0 a 4095)
                                encontrado = true; // Confirma a porta
                            }
                        }
                    }
                    catch (TimeoutException) {
                        continue; // Nenhum dado chegou dentro do timeout
                    }
                }

                if (encontrado) {
                    Console.WriteLine("STM32 encontrado em " + nomePorta + "!\n");
                    return portaTeste; // Retorna a porta já aberta, pronta para ser usada
                }
                
                portaTeste.Close(); // Só fecha se a porta NÃO for o STM
            }
            return null; // Nenhuma das portas testadas correspondeu ao protocolo
        }

        // Lê continuamente da porta serial, decodifica os pacotes de 4 bytes e envia cada leitura válida para a API HTTP
        static void RodarModoReal(SerialPort porta, HttpClient http, string urlApi) {
            while (true) { 
                try {
                    if (porta.BytesToRead > 12) { // Se houver mais de 12 bytes acumulados no buffer, descarta tudo para evitar leituras atrasadas
                        porta.DiscardInBuffer();
                    }

                    if (porta.BytesToRead >= 4) { // Só passa um pacote que esteja completo (4 bytes)
                        int primeiroByte = porta.ReadByte(); // Lê o próximo byte disponível

                        if (primeiroByte == 0xFF) { // O byte 0xFF garante que está no início de um pacote
                            int highByte = porta.ReadByte();    // Byte alto da leitura ADC
                            int lowByte = porta.ReadByte();     // Byte baixo da leitura ADC
                            int filtroByte = porta.ReadByte();  // Estado do filtro (0 ou 1)

                            int leituraAdc = (highByte << 8) | lowByte; // Reconstrói o valor de 12 bits a partir dos dois bytes
                            bool filtroAtivo = (filtroByte == 1); // Converte o byte em um booleano

                            if (leituraAdc >= 0 && leituraAdc <= 4095) {
                                Console.WriteLine($"STM32 - Hex recebido: 0xFF 0x{highByte:X2} 0x{lowByte:X2} 0x{filtroByte:X2} | Valor real: {leituraAdc}");
                                ProcessarLeitura(leituraAdc, filtroAtivo, http, urlApi); // Converte para percentual, aplica o filtro e envia para a API
                            } 
                            else {
                                Console.WriteLine("AVISO - Leitura fora da faixa: " + leituraAdc);
                            }
                        }
                        // Se o primeiro byte lido não for 0xFF, ele é descartado
                    } 
                    else {
                        Thread.Sleep(5); // Se não houver um pacote completo disponível, aguarda 5ms para checar novamente
                    }
                } 
                catch (TimeoutException) { // Timeout de leitura
                }
                catch (System.IO.IOException) {
                    Console.WriteLine("\n[ERRO FATAL] O cabo USB foi desconectado!");
                    break; 
                }
            }
            porta.Close(); // Fecha a porta de forma organizada ao sair do laço
        }

        // Converte a leitura do ADC (0-4095) em percentual (0-100%), aplica o filtro de média e envia o resultado para a API
        static void ProcessarLeitura(int leitura, bool filtroSolicitado, HttpClient http, string urlApi) {
            double umidade = (leitura / 4095.0) * 100.0; // Regra de três para conversão para percentual
            double valorFinal;
            
            if (filtroSolicitado) {  // Filtro ativado: aplica a média sobre as últimas amostras
                valorFinal = AplicarFiltroMediaMovel(umidade);
            } 
            else { // Filtro desativado: limpa o histórico acumulado e usa o valor bruto convertido
                historicoFiltro.Clear(); 
                valorFinal = umidade;
            }
            EnviarParaApi(http, urlApi, valorFinal, filtroSolicitado); // Envia o valor final (filtrado ou não) para o servidor via HTTP/JSON
        }

        // Implementa um filtro de média móvel simples: mantém uma janela das últimas TAMANHO_FILTRO amostras e retorna a média aritmética delas
        static double AplicarFiltroMediaMovel(double novoValor) {
            historicoFiltro.Add(novoValor); // Adiciona a nova amostra ao final da lista

            if (historicoFiltro.Count > TAMANHO_FILTRO) {
                historicoFiltro.RemoveAt(0); // Remove a amostra mais antiga quando a janela excede o tamanho máximo definido
            }
            
            double soma = 0;
            foreach (double valor in historicoFiltro) { // Soma todas as amostras atualmente na janela
                soma += valor;
            }

            return soma / historicoFiltro.Count; // Retorna a média aritmética da janela atual
        }

        // Monta o corpo JSON manualmente e envia via HTTP POST para o servidor Node.js
        static void EnviarParaApi(HttpClient http, string urlApi, double valorUmidade, bool filtroAtivo) {
            string filtroTexto = filtroAtivo ? "true" : "false"; // Converte o booleano em texto ("true"/"false")
            // Formata o valor com 2 casas decimais e garante que o separador decimal seja sempre '.'
            string valorTexto = valorUmidade.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            
            // Monta manualmente a string JSON esperada pela API: {"valor": 42.13, "filtro_ativo": true}
            string json = "{\"valor\":" + valorTexto + ",\"filtro_ativo\":" + filtroTexto + "}";
            // Empacota o JSON como corpo da requisição HTTP
            StringContent conteudo = new StringContent(json, Encoding.UTF8, "application/json");
            
            try { // Envia a requisição POST e aguarda a resposta, de forma que a próxima leitura só é enviada após esta terminar
                HttpResponseMessage resposta = http.PostAsync(urlApi, conteudo).Result;
                string corpoResposta = resposta.Content.ReadAsStringAsync().Result; // Lê o JSON devolvido pelo servidor
                
                if (resposta.IsSuccessStatusCode) { // Status HTTP 2xx: o servidor aceitou e processou a leitura
                    Console.WriteLine("Enviado: " + valorTexto + "% (Filtro=" + filtroAtivo + ") -> API: OK");
                } 
                else { // O servidor respondeu, mas com um código de erro (ex.: 422 para valor inválido): exibe o motivo retornado
                    Console.WriteLine("ERRO - API respondeu " + (int)resposta.StatusCode + ": " + corpoResposta);
                }
            } 
            catch (Exception erro) { // Falha de rede/conexão (ex.: servidor Node.js não está rodando)
                Console.WriteLine("ERRO - Falha ao enviar API: " + erro.Message);
            }
        }
    }
}