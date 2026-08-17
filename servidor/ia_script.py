# Módulo: Classificação automática (IA)
# Este script é acionado pelo servidor Node.js uma vez para cada leitura recebida

import sys
import os
import warnings # Usado para silenciar avisos não críticos do scikit-learn
import joblib   # Biblioteca usada para carregar o modelo treinado salvo

# Ignora avisos do scikit-learn (ex.: sobre nomes de features ausentes)
warnings.filterwarnings("ignore")

# Lê o valor recebido, carrega o modelo salvo, classifica a leitura e imprime apenas o nome da classe resultante
def main():
    if len(sys.argv) < 2: # sys.argv[0] é sempre o nome do script; se não houver sys.argv[1], nenhum valor foi passado
        print("ERRO: Nenhum valor fornecido")
        return

    try:
        valor = float(sys.argv[1]) # Converte o argumento de texto (ex.: "42.13") para um número float
    except ValueError: # Caso o argumento não seja um número válido, evita que o script quebre
        print("ERRO: Valor inválido")
        return

    caminho_modelo = 'modelo_ia.pkl' # Nome do arquivo do modelo treinado

    if not os.path.exists(caminho_modelo): # Verifica se o modelo já foi treinado e existe na pasta antes de tentar carregá-lo
        print("ERRO: Arquivo modelo_ia.pkl nao encontrado. Rode 'treinar_modelo.py' primeiro.")
        return

    # Carrega o modelo da IA previamente treinada
    modelo_ia = joblib.load(caminho_modelo)

    # Converte os rótulos numéricos produzidos pelo scikit-learn em nomes exibidos no sistema
    MAPA_CLASSIFICACAO = {
        0: "Seco", 1: "PoucoUmido", 2: "Ideal", 3: "MuitoUmido", 4: "Encharcado"
    }

    # Faz a classificação
    entrada = [[valor]] # O scikit-learn espera uma matriz
    previsao_numerica = modelo_ia.predict(entrada)[0] # predict() retorna um array; pegamos o primeiro elemento, que é o rótulo numérico previsto (0-4)
    classe = MAPA_CLASSIFICACAO[previsao_numerica] # Traduz o rótulo numérico para o nome de classe correspondente

    # Imprime o nome da classe para o Node.js capturar e usar como resultado da classificação
    print(classe)

if __name__ == "__main__": # Garante que main() só seja executado quando o arquivo é rodado diretamente
    main()
