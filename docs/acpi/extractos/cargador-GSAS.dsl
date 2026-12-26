// Extracto decompilado (iasl) de las tablas ACPI del HP OMEN 15 placa 8EDD.
// Fuente: docs/acpi/tablas-decompiladas/SSD8.dsl

            Method (GSAS, 0, NotSerialized)
            {
                Local0 = Package (0x03)
                    {
                        Zero, 
                        0x04, 
                        Buffer (0x04){}
                    }
                DerefOf (Local0 [0x02]) [Zero] = \_SB.PC00.LPCB.GADS /* External reference */
                DerefOf (Local0 [0x02]) [One] = 0xAE
                DerefOf (Local0 [0x02]) [0x02] = Zero
                DerefOf (Local0 [0x02]) [0x03] = \_SB.PC00.LPCB.ADPW /* External reference */
                Return (Local0)
            }
