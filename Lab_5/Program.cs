using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TransportOptimization
{
    class Program
    {
        static List<string> currentProtocol = new List<string>();

        static void Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine("===================================================================");
            Console.WriteLine(" РОЗВ'ЯЗАННЯ ТРАНСПОРТНОЇ ЗАДАЧІ (МЕТОД ПОТЕНЦІАЛІВ ТА СИМПЛЕКС)");
            Console.WriteLine("===================================================================\n");

            Console.Write("Введіть кількість пунктів відправлення (m - постачальники): ");
            if (!int.TryParse(Console.ReadLine(), out int m) || m <= 0) return;

            Console.Write("Введіть кількість пунктів призначення (n - споживачі): ");
            if (!int.TryParse(Console.ReadLine(), out int n) || n <= 0) return;

            double[,] SP = new double[m, n];
            Console.WriteLine("\nВведіть матрицю вартостей перевезень (по рядках, числа через пробіл):");
            for (int i = 0; i < m; i++)
            {
                double[] row = ReadVector(n);
                for (int j = 0; j < n; j++) SP[i, j] = row[j];
            }

            Console.WriteLine("\nВведіть вектор запасів постачальників (через пробіл):");
            double[] PO = ReadVector(m);

            Console.WriteLine("\nВведіть вектор заявок споживачів (через пробіл):");
            double[] PN = ReadVector(n);

            Console.WriteLine("\nОберіть метод побудови опорного плану перевезень:");
            Console.WriteLine("1 - Метод північно-західного кута");
            Console.WriteLine("2 - Метод мінімального елемента");
            Console.Write("Ваш вибір (1 або 2): ");
            string choice = Console.ReadLine().Trim();

            Log("\nЗгенерований протокол обчислення:");
            Log("Матриця вартостей:");
            PrintMatrix(SP);

            Log("Вектор запасів:");
            Log(string.Join(" ", PO));

            Log("Вектор заявок:");
            Log(string.Join(" ", PN));
            // ПЕРЕВІРКА НА ЗБАЛАНСОВАНІСТЬ
            BalanceProblem(ref SP, ref PO, ref PN);

            double[,] plan = new double[PO.Length, PN.Length];
            bool[,] basic = new bool[PO.Length, PN.Length];
            // ПОБУДОВА ОПОРНОГО ПЛАНУ
            if (choice == "2")
            {
                MinElementMethod(SP, (double[])PO.Clone(), (double[])PN.Clone(), plan, basic);
            }
            else
            {
                NorthWestCorner(SP, (double[])PO.Clone(), (double[])PN.Clone(), plan, basic);
            }
            // ОПТИМІЗАЦІЯ МЕТОДОМ ПОТЕНЦІАЛІВ
            ModiMethod(SP, plan, basic);
            // РОЗВ'ЯЗАННЯ СИМПЛЕКС-МЕТОДОМ
            SolveWithSimplex(SP, PO, PN);

            PromptSaveToFile();
        }

        // МЕТОДИ ТРАНСПОРТНОЇ ЗАДАЧІ
        static void BalanceProblem(ref double[,] SP, ref double[] PO, ref double[] PN)
        {
            double sumPO = PO.Sum();
            double sumPN = PN.Sum();

            if (Math.Abs(sumPO - sumPN) < 1e-9) return;

            Log("\nЗадача є відкритою. Балансуємо...");
            int rows = PO.Length;
            int cols = PN.Length;

            if (sumPO > sumPN)
            {
                Log("Додано фіктивний пункт призначення.");
                double[] newPN = new double[cols + 1];
                Array.Copy(PN, newPN, cols);
                newPN[cols] = sumPO - sumPN;
                PN = newPN;

                double[,] newSP = new double[rows, cols + 1];
                for (int i = 0; i < rows; i++)
                {
                    for (int j = 0; j < cols; j++) newSP[i, j] = SP[i, j];
                    newSP[i, cols] = 0;
                }
                SP = newSP;
            }
            else
            {
                Log("Додано фіктивний пункт відправлення.");
                double[] newPO = new double[rows + 1];
                Array.Copy(PO, newPO, rows);
                newPO[rows] = sumPN - sumPO;
                PO = newPO;

                double[,] newSP = new double[rows + 1, cols];
                for (int i = 0; i < rows; i++)
                {
                    for (int j = 0; j < cols; j++) newSP[i, j] = SP[i, j];
                }
                for (int j = 0; j < cols; j++) newSP[rows, j] = 0;
                SP = newSP;
            }
        }

        static void NorthWestCorner(double[,] SP, double[] PO, double[] PN, double[,] plan, bool[,] basic)
        {
            Log("\nПошук опорного плану перевезень методом північно-західного кута:");
            int rows = PO.Length;
            int cols = PN.Length;
            int i = 0, j = 0;

            List<string> sequence = new List<string>();

            while (i < rows && j < cols)
            {
                double take = Math.Min(PO[i], PN[j]);
                plan[i, j] = take;
                basic[i, j] = true;
                sequence.Add($"(х{i + 1}{j + 1} = {take})");

                PO[i] -= take;
                PN[j] -= take;

                if (PO[i] == 0 && i < rows - 1) i++;
                else j++;
            }

            Log("Послідовність заповнення таблиці:");
            Log(string.Join(" -> ", sequence));

            Log("Опорний план перевезень:");
            PrintPlan(plan, basic);

            double cost = CalculateCost(SP, plan);
            Log($"Вартість перевезень за опорним планом:\nS = {GetCostString(SP, plan)} = {cost}");
        }

        static void MinElementMethod(double[,] SP, double[] PO, double[] PN, double[,] plan, bool[,] basic)
        {
            Log("\nПошук опорного плану перевезень методом мінімального елемента:");
            int rows = PO.Length;
            int cols = PN.Length;

            var cells = new List<Tuple<int, int>>();
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                    cells.Add(Tuple.Create(i, j));

            cells = cells.OrderBy(c => SP[c.Item1, c.Item2]).ToList();
            List<string> sequence = new List<string>();

            foreach (var cell in cells)
            {
                int i = cell.Item1;
                int j = cell.Item2;
                if (PO[i] > 0 && PN[j] > 0)
                {
                    double take = Math.Min(PO[i], PN[j]);
                    plan[i, j] = take;
                    basic[i, j] = true;
                    PO[i] -= take;
                    PN[j] -= take;
                    sequence.Add($"(х{i + 1}{j + 1} = {take})");
                }
            }

            int basicCount = 0;
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                    if (basic[i, j]) basicCount++;

            if (basicCount < rows + cols - 1)
            {
                for (int i = 0; i < rows && basicCount < rows + cols - 1; i++)
                {
                    for (int j = 0; j < cols && basicCount < rows + cols - 1; j++)
                    {
                        if (!basic[i, j])
                        {
                            basic[i, j] = true;
                            plan[i, j] = 0;
                            basicCount++;
                        }
                    }
                }
            }

            Log("Послідовність заповнення таблиці:");
            Log(string.Join(" -> ", sequence));

            Log("Опорний план перевезень:");
            PrintPlan(plan, basic);

            double cost = CalculateCost(SP, plan);
            Log($"Вартість перевезень за опорним планом:\nS = {GetCostString(SP, plan)} = {cost}");
        }

        static void ModiMethod(double[,] SP, double[,] plan, bool[,] basic)
        {
            int rows = SP.GetLength(0);
            int cols = SP.GetLength(1);

            while (true)
            {
                Log("\nПошук оптимального плану перевезень методом потенціалів:");
                double?[] u = new double?[rows];
                double?[] v = new double?[cols];
                u[0] = 0;

                bool changed = true;
                while (changed)
                {
                    changed = false;
                    for (int i = 0; i < rows; i++)
                    {
                        for (int j = 0; j < cols; j++)
                        {
                            if (basic[i, j])
                            {
                                if (u[i].HasValue && !v[j].HasValue) { v[j] = SP[i, j] - u[i].Value; changed = true; }
                                else if (!u[i].HasValue && v[j].HasValue) { u[i] = SP[i, j] - v[j].Value; changed = true; }
                            }
                        }
                    }
                }

                Log("Потенціали постачальників:");
                Log(string.Join(" ", u.Select(val => val.ToString())));
                Log("Потенціали споживачів:");
                Log(string.Join(" ", v.Select(val => val.ToString())));

                double[,] ind = new double[rows, cols];
                double maxDiff = 0;
                int probI = -1, probJ = -1;
                List<string> problematicCells = new List<string>();

                for (int i = 0; i < rows; i++)
                {
                    for (int j = 0; j < cols; j++)
                    {
                        if (!basic[i, j])
                        {
                            ind[i, j] = u[i].Value + v[j].Value;
                            if (ind[i, j] > SP[i, j])
                            {
                                problematicCells.Add($"[{i + 1}, {j + 1}]");
                                double diff = ind[i, j] - SP[i, j];
                                if (diff > maxDiff)
                                {
                                    maxDiff = diff;
                                    probI = i; probJ = j;
                                }
                            }
                        }
                    }
                }

                Log("Непрямі вартості:");
                for (int i = 0; i < rows; i++)
                {
                    string rowStr = "";
                    for (int j = 0; j < cols; j++)
                        rowStr += basic[i, j] ? "x " : $"{ind[i, j]} ";
                    Log(rowStr);
                }

                if (problematicCells.Count == 0)
                {
                    Log("Умова оптимальності виконується.");
                    Log("Знайдено оптимальний план перевезень:");
                    PrintPlan(plan, basic);
                    double finalCost = CalculateCost(SP, plan);
                    Log($"Вартість перевезень за оптимальним планом:\nS = {GetCostString(SP, plan)} = {finalCost}");
                    break;
                }

                Log("Умова оптимальності не виконується.");
                Log($"Знайдено «проблемні» клітини: {string.Join("; ", problematicCells)}");

                List<Tuple<int, int>> path = new List<Tuple<int, int>>();
                path.Add(Tuple.Create(probI, probJ));
                FindCycle(probI, probJ, true, path, basic, probI, probJ);

                Log("Побудовано цикл:");
                string[,] cycleGrid = new string[rows, cols];
                for (int i = 0; i < rows; i++)
                    for (int j = 0; j < cols; j++) cycleGrid[i, j] = "x";

                for (int k = 0; k < path.Count; k++)
                    cycleGrid[path[k].Item1, path[k].Item2] = k % 2 == 0 ? "+" : "-";

                cycleGrid[probI, probJ] = "λ";

                for (int i = 0; i < rows; i++)
                {
                    string rowStr = "";
                    for (int j = 0; j < cols; j++) rowStr += $"{cycleGrid[i, j],9} ";
                    Log(rowStr);
                }

                double lambda = double.MaxValue;
                Tuple<int, int> minMinusCell = null;

                for (int k = 1; k < path.Count; k += 2)
                {
                    double val = plan[path[k].Item1, path[k].Item2];
                    if (val < lambda)
                    {
                        lambda = val;
                        minMinusCell = path[k];
                    }
                }

                Log($"Знайдено значення λ: {lambda}, економія: {maxDiff}");

                for (int k = 0; k < path.Count; k++)
                {
                    int r = path[k].Item1, c = path[k].Item2;
                    if (k % 2 == 0) plan[r, c] += lambda;
                    else plan[r, c] -= lambda;
                }

                basic[probI, probJ] = true;
                basic[minMinusCell.Item1, minMinusCell.Item2] = false;

                Log("Новий план перевезень:");
                PrintPlan(plan, basic);
                Log($"Вартість перевезень за новим планом:\nS = {GetCostString(SP, plan)} = {CalculateCost(SP, plan)}");
            }
        }

        static bool FindCycle(int r, int c, bool isHoriz, List<Tuple<int, int>> path, bool[,] basic, int startR, int startC)
        {
            int rows = basic.GetLength(0);
            int cols = basic.GetLength(1);

            if (isHoriz)
            {
                for (int j = 0; j < cols; j++)
                {
                    if (j != c && (basic[r, j] || (r == startR && j == startC)))
                    {
                        if (r == startR && j == startC && path.Count > 2) return true;
                        if (!path.Contains(Tuple.Create(r, j)))
                        {
                            path.Add(Tuple.Create(r, j));
                            if (FindCycle(r, j, false, path, basic, startR, startC)) return true;
                            path.RemoveAt(path.Count - 1);
                        }
                    }
                }
            }
            else
            {
                for (int i = 0; i < rows; i++)
                {
                    if (i != r && (basic[i, c] || (i == startR && c == startC)))
                    {
                        if (i == startR && c == startC && path.Count > 2) return true;
                        if (!path.Contains(Tuple.Create(i, c)))
                        {
                            path.Add(Tuple.Create(i, c));
                            if (FindCycle(i, c, true, path, basic, startR, startC)) return true;
                            path.RemoveAt(path.Count - 1);
                        }
                    }
                }
            }
            return false;
        }

        // ІНТЕГРАЦІЯ ІЗ СИМПЛЕКС-МЕТОДОМ
        static void SolveWithSimplex(double[,] SP, double[] PO, double[] PN)
        {
            Log("\nНаведемо приклад пошук розвʼязку транспортної задачі симплекс-методом:");
            int m = PO.Length;
            int n = PN.Length;
            int vars = m * n;
            int constr = m + n;

            Log("Пошук оптимального розвʼязку задачі лінійного програмування:");

            List<string> zTerms = new List<string>();
            List<string> zTermsMax = new List<string>();
            int idx = 1;
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    string varStr = Math.Abs(SP[i, j] - 1.0) < 1e-9 ? $"x{idx}" : $"{SP[i, j]}x{idx}";
                    zTerms.Add(varStr);
                    zTermsMax.Add($"- {varStr}");
                    idx++;
                }
            }
            Log("Постановка задачі:\nZ= " + string.Join(" + ", zTerms).Replace("+ -", "- ") + " -> min");
            Log("Перехід до задачі максимізації функції мети Z':\nZ' =" + string.Join(" ", zTermsMax).Replace(" - ", " -") + " -> max");

            Log("Обмеження:");
            double[,] table = new double[constr + 1, vars + 1];
            string[] rowHeaders = new string[constr + 1];
            string[] colHeaders = new string[vars + 1];

            for (int v = 0; v < vars; v++) colHeaders[v] = $"-x{v + 1}";
            colHeaders[vars] = "1";

            idx = 0;
            for (int i = 0; i < m; i++)
            {
                string eq = "";
                for (int j = 0; j < n; j++)
                {
                    table[i, i * n + j] = 1.0;
                    eq += $"- x{i * n + j + 1} ";
                }
                table[i, vars] = PO[i];
                rowHeaders[i] = $"y{i + 1}";
                Log(eq.Trim() + $" + {PO[i]} >= 0");
            }

            for (int j = 0; j < n; j++)
            {
                string eq = "";
                for (int i = 0; i < m; i++)
                {
                    table[m + j, i * n + j] = -1.0;
                    eq += $"x{i * n + j + 1} + ";
                }
                table[m + j, vars] = -PN[j];
                rowHeaders[m + j] = $"y{m + j + 1}";
                Log(eq.TrimEnd('+', ' ') + $" - {PN[j]} >= 0");
            }
            Log($"x[j]>=0, j=1,{vars}");

            for (int i = 0; i < m; i++)
                for (int j = 0; j < n; j++)
                    table[constr, i * n + j] = SP[i, j];
            rowHeaders[constr] = "Z";

            Log("\nВхідна симплекс-таблиця:");
            LogMatrixLPP(table, rowHeaders, colHeaders);

            // ФАЗА 1 - Пошук опорного розв'язку
            while (true)
            {
                int r = -1;
                for (int i = 0; i < constr; i++)
                {
                    if (table[i, vars] < -1e-9) { r = i; break; }
                }

                if (r == -1) break;

                int s = -1;
                for (int j = 0; j < vars; j++)
                {
                    if (table[r, j] < -1e-9) { s = j; break; }
                }

                if (s == -1) { Log("Система суперечлива!"); return; }

                int pivotRow = r;
                double minRatio = double.MaxValue;
                for (int i = 0; i < constr; i++)
                {
                    if (table[i, s] > 1e-9)
                    {
                        double ratio = table[i, vars] / table[i, s];
                        if (ratio >= 0 && ratio < minRatio)
                        {
                            minRatio = ratio;
                            pivotRow = i;
                        }
                    }
                }

                table = DoSimplexMJEStep(table, pivotRow, s);
                SwapLPPHeaders(ref rowHeaders[pivotRow], ref colHeaders[s]);
            }

            Log("Знайдено опорний розв'язок:");
            Log("Симплекс-таблиця:");
            LogMatrixLPP(table, rowHeaders, colHeaders);

            double[] currentX = new double[vars];
            for (int v = 0; v < vars; v++)
            {
                for (int i = 0; i < constr; i++)
                {
                    if (rowHeaders[i] == $"x{v + 1}") currentX[v] = table[i, vars];
                }
            }
            Log($"Х = ({string.Join("; ", currentX.Select(x => $"{x:F2}"))})");

            PrintSimplexPlanAndCost(currentX, SP, m, n, "опорний");

            // ФАЗА 2 - Оптимальний розв'язок
            while (true)
            {
                int s = -1;
                double minZ = -1e-9;
                for (int j = 0; j < vars; j++)
                {
                    if (table[constr, j] < minZ) { minZ = table[constr, j]; s = j; }
                }

                if (s == -1) break;

                int pivotRow = -1;
                double minRatio = double.MaxValue;
                for (int i = 0; i < constr; i++)
                {
                    if (table[i, s] > 1e-9)
                    {
                        double ratio = table[i, vars] / table[i, s];
                        if (ratio >= 0 && ratio < minRatio)
                        {
                            minRatio = ratio;
                            pivotRow = i;
                        }
                    }
                }

                if (pivotRow == -1) { Log("Функція не обмежена!"); return; }

                table = DoSimplexMJEStep(table, pivotRow, s);
                SwapLPPHeaders(ref rowHeaders[pivotRow], ref colHeaders[s]);
            }

            Log("Знайдено оптимальний розв'язок:");
            Log("Симплекс-таблиця:");
            LogMatrixLPP(table, rowHeaders, colHeaders);

            double[] optX = new double[vars];
            for (int v = 0; v < vars; v++)
            {
                for (int i = 0; i < constr; i++)
                {
                    if (rowHeaders[i] == $"x{v + 1}") optX[v] = table[i, vars];
                }
            }

            Log($"X = ({string.Join("; ", optX.Select(x => $"{x:F2}"))})");
            Log($"Min (Z) = {-table[constr, vars]:F2}");

            PrintSimplexPlanAndCost(optX, SP, m, n, "оптимальний");
        }

        // ДОПОМІЖНІ МЕТОДИ
        static void PrintSimplexPlanAndCost(double[] X, double[,] SP, int m, int n, string planName)
        {
            Log($"\nЗнайдено {planName} план перевезень:");
            double[,] plan = new double[m, n];
            for (int i = 0; i < m; i++)
            {
                string rowStr = "";
                for (int j = 0; j < n; j++)
                {
                    double val = X[i * n + j];
                    plan[i, j] = val;
                    if (Math.Abs(val) < 1e-9) rowStr += "  x ";
                    else rowStr += $"{val,3} ";
                }
                Log(rowStr);
            }

            List<string> terms = new List<string>();
            double totalCost = 0;
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    if (plan[i, j] > 1e-9)
                    {
                        terms.Add($"{plan[i, j]} * {SP[i, j]}");
                        totalCost += plan[i, j] * SP[i, j];
                    }
                }
            }
            Log($"Вартість перевезень за {planName} планом:\nS = " + string.Join(" + ", terms) + $" = {totalCost}\n");
        }

        static double[,] DoSimplexMJEStep(double[,] matrix, int r, int s)
        {
            int rows = matrix.GetLength(0);
            int cols = matrix.GetLength(1);
            double[,] next = new double[rows, cols];
            double pivot = matrix[r, s];

            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < cols; j++)
                {
                    if (i == r && j == s) next[i, j] = 1.0;
                    else if (i == r) next[i, j] = matrix[r, j];
                    else if (j == s) next[i, j] = -matrix[i, s];
                    else next[i, j] = matrix[i, j] * pivot - matrix[i, s] * matrix[r, j];

                    next[i, j] /= pivot;
                }
            }
            return next;
        }

        static void SwapLPPHeaders(ref string rowHeader, ref string colHeader)
        {
            string oldCol = colHeader;
            colHeader = "-" + rowHeader;
            rowHeader = oldCol.Replace("-", "");
        }

        static double CalculateCost(double[,] SP, double[,] plan)
        {
            double sum = 0;
            for (int i = 0; i < SP.GetLength(0); i++)
                for (int j = 0; j < SP.GetLength(1); j++)
                    sum += plan[i, j] * SP[i, j];
            return sum;
        }

        static string GetCostString(double[,] SP, double[,] plan)
        {
            List<string> terms = new List<string>();
            for (int i = 0; i < SP.GetLength(0); i++)
            {
                for (int j = 0; j < SP.GetLength(1); j++)
                {
                    if (plan[i, j] > 0) terms.Add($"{plan[i, j]} * {SP[i, j]}");
                }
            }
            return string.Join(" + ", terms);
        }

        static void PrintMatrix(double[,] matrix)
        {
            int rows = matrix.GetLength(0);
            int cols = matrix.GetLength(1);
            for (int i = 0; i < rows; i++)
            {
                string rowStr = "";
                for (int j = 0; j < cols; j++) rowStr += $"{matrix[i, j]} ";
                Log(rowStr);
            }
        }

        static void PrintPlan(double[,] plan, bool[,] basic)
        {
            for (int i = 0; i < plan.GetLength(0); i++)
            {
                string rowStr = "";
                for (int j = 0; j < plan.GetLength(1); j++)
                    rowStr += basic[i, j] ? $"{plan[i, j],3} " : "  x ";
                Log(rowStr);
            }
        }

        static double[] ReadVector(int n)
        {
            double[] vector = new double[n];
            while (true)
            {
                string[] inputs = Console.ReadLine().Trim().Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (inputs.Length == n)
                {
                    bool valid = true;
                    for (int i = 0; i < n; i++)
                    {
                        if (!double.TryParse(inputs[i].Replace('.', ','), out vector[i]))
                        {
                            valid = false;
                            break;
                        }
                    }
                    if (valid) return vector;
                }
                Console.WriteLine($"Помилка: потрібно ввести рівно {n} чисел (через пробіл). Спробуйте ще раз.");
            }
        }

        static void Log(string message, bool writeLine = true)
        {
            if (writeLine)
            {
                Console.WriteLine(message);
                currentProtocol.Add(message);
            }
            else
            {
                Console.Write(message);
                if (currentProtocol.Count == 0) currentProtocol.Add("");
                currentProtocol[currentProtocol.Count - 1] += message;
            }
        }

        static void LogMatrixLPP(double[,] matrix, string[] rowHeaders, string[] colHeaders)
        {
            int rows = matrix.GetLength(0);
            int cols = matrix.GetLength(1);

            string header = "         ";
            for (int j = 0; j < cols; j++) header += $"{colHeaders[j],5} ";
            Log(header);

            for (int i = 0; i < rows; i++)
            {
                string rowStr = $"{rowHeaders[i],4} =";
                for (int j = 0; j < cols; j++) rowStr += $"{matrix[i, j],6:F2} ";
                Log(rowStr);
            }
            Log("");
        }

        static void PromptSaveToFile()
        {
            Console.Write("\nБажаєте зберегти цей протокол у текстовий файл? (т/н): ");
            string answer = Console.ReadLine()?.Trim().ToLower();
            if (answer == "т" || answer == "y" || answer == "так")
            {
                string filename = $"Protocol_Transport_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
                File.WriteAllLines(filename, currentProtocol);
                Console.WriteLine($"\nФайл успішно збережено під назвою: {filename}");
            }
        }
    }
}