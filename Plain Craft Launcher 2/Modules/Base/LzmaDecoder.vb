' Pure managed VB.NET decoder for standalone LZMA1 (.lzma / FORMAT_ALONE) streams.
' Implemented directly from the open LZMA1 specification for decompressing the embedded resource bundle.
Public Module LzmaDecoder

    Private Const ProbScaleBits As Integer = 11
    Private Const ProbOne As Integer = 1 << ProbScaleBits
    Private Const ProbHalf As Integer = ProbOne >> 1
    Private Const AdaptShift As Integer = 5
    Private Const RangeMin As UInteger = &H1000000UI

    Private Const StateCount As Integer = 12
    Private Const LenCtxCount As Integer = 4
    Private Const MinMatchLen As Integer = 2
    Private Const PosSlotBits As Integer = 6
    Private Const AlignBits As Integer = 4
    Private Const DirectModelStart As Integer = 4
    Private Const DirectModelEnd As Integer = 14
    Private Const TotalFullDists As Integer = 128

    ''' <summary>
    ''' Decompresses a standalone .lzma buffer (5-byte props + 8-byte LE uncompressed length + payload).
    ''' </summary>
    Public Function Decompress(Input As Byte()) As Byte()
        If Input Is Nothing OrElse Input.Length < 13 Then
            Throw New InvalidDataException("Invalid LZMA header.")
        End If

        Dim Props As Integer = Input(0)
        If Props >= 9 * 5 * 5 Then
            Throw New InvalidDataException("Invalid LZMA properties byte.")
        End If
        Dim Lc As Integer = Props Mod 9
        Dim RemProps As Integer = Props \ 9
        Dim Lp As Integer = RemProps Mod 5
        Dim Pb As Integer = RemProps \ 5

        Dim DictSize As UInteger = BitConverter.ToUInt32(Input, 1)
        Dim OutLenRaw As ULong = BitConverter.ToUInt64(Input, 5)
        Dim HasKnownLength As Boolean = (OutLenRaw <> ULong.MaxValue)
        If HasKnownLength AndAlso OutLenRaw > CULng(Integer.MaxValue) Then
            Throw New InvalidDataException("LZMA stream length unsupported.")
        End If
        Dim ExpectedLen As Integer = If(HasKnownLength, CInt(OutLenRaw), 0)
        Dim PosMask As Integer = (1 << Pb) - 1
        Dim LpMask As Integer = (1 << Lp) - 1

        Dim InitialCap As Integer = If(HasKnownLength, Math.Max(ExpectedLen, 1), Math.Min(Math.Max(Input.Length * 4, 4096), 64 * 1024 * 1024))
        Dim Output(InitialCap - 1) As Byte
        Dim OutPos As Integer = 0
        Dim EnsureCap As Action(Of Integer) =
            Sub(Extra As Integer)
                If OutPos + Extra > Output.Length Then
                    Dim NewSize As Integer = Math.Max(Output.Length * 2, OutPos + Extra)
                    Array.Resize(Output, NewSize)
                End If
            End Sub

        Dim Reader As New RangeReader(Input, 13)

        ' Probability tables
        Dim IsMatch = CreateProbs(StateCount * 16)
        Dim IsRep = CreateProbs(StateCount)
        Dim IsRepG0 = CreateProbs(StateCount)
        Dim IsRepG1 = CreateProbs(StateCount)
        Dim IsRepG2 = CreateProbs(StateCount)
        Dim IsRep0Long = CreateProbs(StateCount * 16)

        Dim PosSlotTrees(LenCtxCount - 1)() As Integer
        For i As Integer = 0 To LenCtxCount - 1
            PosSlotTrees(i) = CreateProbs(1 << PosSlotBits)
        Next
        Dim SpecialDistProbs = CreateProbs(TotalFullDists - DirectModelEnd)
        Dim AlignProbs = CreateProbs(1 << AlignBits)

        Dim MatchLenModel As New LengthTable()
        Dim RepLenModel As New LengthTable()

        Dim LitCtxCount As Integer = 1 << (Lc + Lp)
        Dim LitProbs(LitCtxCount - 1)() As Integer
        For i As Integer = 0 To LitCtxCount - 1
            LitProbs(i) = CreateProbs(&H300)
        Next

        ' Decoder state and repeat distances
        Dim State As Integer = 0
        Dim Rep0 As UInteger = 0UI
        Dim Rep1 As UInteger = 0UI
        Dim Rep2 As UInteger = 0UI
        Dim Rep3 As UInteger = 0UI
        Dim PrevByte As Byte = 0

        While (Not HasKnownLength) OrElse (OutPos < ExpectedLen)
            Dim PosState As Integer = OutPos And PosMask
            Dim StatePosIdx As Integer = (State << 4) + PosState

            If Reader.ReadBit(IsMatch, StatePosIdx) = 0 Then
                ' Literal byte
                Dim LitIdx As Integer = ((OutPos And LpMask) << Lc) + (CInt(PrevByte) >> (8 - Lc))
                Dim Table = LitProbs(LitIdx)
                Dim Symbol As Integer = 1

                If State >= 7 Then
                    Dim MatchOff As Long = CLng(OutPos) - CLng(Rep0) - 1L
                    Dim MatchByte As Integer = If(MatchOff >= 0 AndAlso MatchOff < OutPos, CInt(Output(CInt(MatchOff))), 0)
                    While Symbol < &H100
                        Dim RefBit As Integer = (MatchByte >> 7) And 1
                        MatchByte = (MatchByte << 1) And &HFF
                        Dim DecBit As Integer = Reader.ReadBit(Table, ((1 + RefBit) << 8) + Symbol)
                        Symbol = (Symbol << 1) Or DecBit
                        If RefBit <> DecBit Then Exit While
                    End While
                End If

                While Symbol < &H100
                    Symbol = (Symbol << 1) Or Reader.ReadBit(Table, Symbol)
                End While

                PrevByte = CByte(Symbol And &HFF)
                EnsureCap(1)
                Output(OutPos) = PrevByte
                OutPos += 1

                If State < 4 Then
                    State = 0
                ElseIf State < 10 Then
                    State -= 3
                Else
                    State -= 6
                End If
            Else
                Dim MatchLen As Integer
                If Reader.ReadBit(IsRep, State) <> 0 Then
                    ' Repeated match
                    If Reader.ReadBit(IsRepG0, State) = 0 Then
                        If Reader.ReadBit(IsRep0Long, StatePosIdx) = 0 Then
                            State = If(State < 7, 9, 11)
                            MatchLen = 1
                            Dim CopyPos As Long = CLng(OutPos) - CLng(Rep0) - 1L
                            If CopyPos < 0 Then Throw New InvalidDataException("Invalid LZMA short-rep offset.")
                            PrevByte = Output(CInt(CopyPos))
                            EnsureCap(1)
                            Output(OutPos) = PrevByte
                            OutPos += 1
                            Continue While
                        End If
                    Else
                        Dim SelectedDist As UInteger
                        If Reader.ReadBit(IsRepG1, State) = 0 Then
                            SelectedDist = Rep1
                        Else
                            If Reader.ReadBit(IsRepG2, State) = 0 Then
                                SelectedDist = Rep2
                            Else
                                SelectedDist = Rep3
                                Rep3 = Rep2
                            End If
                            Rep2 = Rep1
                        End If
                        Rep1 = Rep0
                        Rep0 = SelectedDist
                    End If
                    MatchLen = RepLenModel.Read(Reader, PosState) + MinMatchLen
                    State = If(State < 7, 8, 11)
                Else
                    ' Standard match with explicit distance
                    Rep3 = Rep2
                    Rep2 = Rep1
                    Rep1 = Rep0
                    MatchLen = MatchLenModel.Read(Reader, PosState) + MinMatchLen
                    State = If(State < 7, 7, 10)

                    Dim LenCtx As Integer = MatchLen - MinMatchLen
                    If LenCtx >= LenCtxCount Then LenCtx = LenCtxCount - 1
                    Dim Slot As Integer = Reader.ReadTree(PosSlotTrees(LenCtx), PosSlotBits)

                    If Slot >= DirectModelStart Then
                        Dim ExtraBits As Integer = (Slot >> 1) - 1
                        Dim DistBase As UInteger = CUInt(2 Or (Slot And 1)) << ExtraBits
                        If Slot < DirectModelEnd Then
                            Dim BaseIdx As Integer = CInt(DistBase) - Slot - 1
                            Rep0 = DistBase + CUInt(Reader.ReadReverseTree(SpecialDistProbs, BaseIdx, ExtraBits))
                        Else
                            Dim MidBits As UInteger = Reader.ReadDirectBits(ExtraBits - AlignBits)
                            Rep0 = DistBase + (MidBits << AlignBits)
                            Rep0 += CUInt(Reader.ReadReverseTree(AlignProbs, 0, AlignBits))
                        End If
                    Else
                        Rep0 = CUInt(Slot)
                    End If

                    If Rep0 = UInteger.MaxValue Then
                        ' End-of-stream marker
                        Exit While
                    End If
                End If

                Dim SrcOffset As Long = CLng(OutPos) - CLng(Rep0) - 1L
                If SrcOffset < 0 Then Throw New InvalidDataException("Invalid LZMA match distance.")
                If HasKnownLength AndAlso OutPos + MatchLen > ExpectedLen Then MatchLen = ExpectedLen - OutPos
                EnsureCap(MatchLen)
                For k As Integer = 0 To MatchLen - 1
                    Dim B As Byte = Output(CInt(SrcOffset) + k)
                    Output(OutPos) = B
                    PrevByte = B
                    OutPos += 1
                Next
            End If
        End While

        If HasKnownLength Then
            If OutPos <> ExpectedLen Then
                Throw New InvalidDataException($"LZMA output truncated: {OutPos}/{ExpectedLen} bytes.")
            End If
            Return Output
        End If
        If OutPos <> Output.Length Then Array.Resize(Output, OutPos)
        Return Output
    End Function

    Private Function CreateProbs(Count As Integer) As Integer()
        Dim Arr(Count - 1) As Integer
        For i As Integer = 0 To Count - 1
            Arr(i) = ProbHalf
        Next
        Return Arr
    End Function

    Private NotInheritable Class RangeReader
        Private ReadOnly _Data As Byte()
        Private _Pos As Integer
        Private _Range As UInteger
        Private _Code As UInteger

        Public Sub New(Data As Byte(), StartOffset As Integer)
            _Data = Data
            _Pos = StartOffset
            _Range = UInteger.MaxValue
            _Code = 0UI
            For i As Integer = 0 To 4
                _Code = (_Code << 8) Or NextByte()
            Next
        End Sub

        Private Function NextByte() As UInteger
            If _Pos < _Data.Length Then
                Dim B As UInteger = _Data(_Pos)
                _Pos += 1
                Return B
            End If
            Return 0UI
        End Function

        Private Sub Refill()
            If _Range < RangeMin Then
                _Range <<= 8
                _Code = (_Code << 8) Or NextByte()
            End If
        End Sub

        Public Function ReadBit(Probs As Integer(), Index As Integer) As Integer
            Dim P As Integer = Probs(Index)
            Dim Bound As UInteger = (_Range >> ProbScaleBits) * CUInt(P)
            If _Code < Bound Then
                _Range = Bound
                Probs(Index) = P + ((ProbOne - P) >> AdaptShift)
                Refill()
                Return 0
            Else
                _Range -= Bound
                _Code -= Bound
                Probs(Index) = P - (P >> AdaptShift)
                Refill()
                Return 1
            End If
        End Function

        Public Function ReadDirectBits(BitCount As Integer) As UInteger
            Dim Acc As UInteger = 0UI
            For i As Integer = 0 To BitCount - 1
                _Range >>= 1
                Acc <<= 1
                If _Code >= _Range Then
                    _Code -= _Range
                    Acc = Acc Or 1UI
                End If
                Refill()
            Next
            Return Acc
        End Function

        Public Function ReadTree(Probs As Integer(), Bits As Integer) As Integer
            Dim Node As Integer = 1
            For i As Integer = 0 To Bits - 1
                Node = (Node << 1) Or ReadBit(Probs, Node)
            Next
            Return Node - (1 << Bits)
        End Function

        Public Function ReadReverseTree(Probs As Integer(), Offset As Integer, Bits As Integer) As Integer
            Dim Node As Integer = 1
            Dim Result As Integer = 0
            For i As Integer = 0 To Bits - 1
                Dim Bit As Integer = ReadBit(Probs, Offset + Node)
                Node = (Node << 1) Or Bit
                Result = Result Or (Bit << i)
            Next
            Return Result
        End Function
    End Class

    Private NotInheritable Class LengthTable
        Private ReadOnly _Choice As Integer() = CreateProbs(2)
        Private ReadOnly _Low(15)() As Integer
        Private ReadOnly _Mid(15)() As Integer
        Private ReadOnly _High As Integer() = CreateProbs(1 << 8)

        Public Sub New()
            For i As Integer = 0 To 15
                _Low(i) = CreateProbs(1 << 3)
                _Mid(i) = CreateProbs(1 << 3)
            Next
        End Sub

        Public Function Read(Reader As RangeReader, PosState As Integer) As Integer
            If Reader.ReadBit(_Choice, 0) = 0 Then
                Return Reader.ReadTree(_Low(PosState), 3)
            End If
            If Reader.ReadBit(_Choice, 1) = 0 Then
                Return 8 + Reader.ReadTree(_Mid(PosState), 3)
            End If
            Return 16 + Reader.ReadTree(_High, 8)
        End Function
    End Class

End Module
