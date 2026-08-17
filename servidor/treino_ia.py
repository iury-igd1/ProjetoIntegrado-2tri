# Módulo: Classificação automática (IA)
# Script executado manualmente para treinar e salvar o modelo de classificação usado
# Modelo escolhido: Árvore de Decisão (DecisionTreeClassifier), adequada porque o problema é simples, o que uma árvore aprende com poucos exemplos

import joblib                                   # Biblioteca usada para salvar o modelo treinado em um arquivo .pkl
from sklearn.tree import DecisionTreeClassifier # Classificador de árvore de decisão do scikit-learn

# Dataset
# Cada item de X contém uma valor de umidade, em porcentagem
X = [
    [0.0], [5.0], [10.0], [15.0], [19.0],                       
    [20.0], [25.0], [30.0], [35.0], [39.0],                     
    [40.0], [45.0], [50.0], [55.0], [60.0], [65.0], [69.0],     
    [70.0], [75.0], [80.0], [84.0],                             
    [85.0], [90.0], [95.0], [100.0]                             
]

# Cada rótulo representa uma das cinco classes de umidade, na mesma ordem de X
y = [
    0, 0, 0, 0, 0, 
    1, 1, 1, 1, 1, 
    2, 2, 2, 2, 2, 2, 2, 
    3, 3, 3, 3, 
    4, 4, 4, 4
]

# Cria, treina e salva o modelo de classificação usado pelo restante do sistema
def main(): 
    print("Treinando o modelo de Inteligência Artificial...")

    modelo_ia = DecisionTreeClassifier() # Cria o classificador com os parâmetros padrões do scikit-learn
    modelo_ia.fit(X, y)                  # Treina o modelo a partir dos exemplos fornecidos

    # Salva o modelo treinado em um arquivo .pkl
    nome_arquivo = 'modelo_ia.pkl'
    joblib.dump(modelo_ia, nome_arquivo)
    
    print(f"Sucesso! Modelo salvo como '{nome_arquivo}'.")

# Garante que o treinamento só ocorra quando o script é executado diretamente
if __name__ == "__main__":
    main()
