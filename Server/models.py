# models.py
from sqlalchemy import Column, Integer, String, DateTime, ForeignKey, JSON, Float, Boolean
from sqlalchemy.sql import func
from sqlalchemy.orm import relationship
from database import Base
import uuid

# 파이썬 클래스가 Base 상속받는 순간, SQLAlchemy가 자동으로 기록함
# 파이썬 클래스 안에 적어둔 변수들이 자동으로 컬럼이랑 1:1 매칭됨

# game_session 테이블
class GameSession(Base):
    __tablename__ = "game_session"

    id = Column(String(36), primary_key=True, index=True, nullable=False, default=lambda: str(uuid.uuid4()))
    start_time = Column(DateTime(timezone=True), server_default=func.now(), nullable=False)
    end_time = Column(DateTime(timezone=True), nullable=True)

    settings = relationship("Settings", back_populates="session", uselist=False, cascade="all, delete-orphan")
    save_data = relationship("SaveData", back_populates="session", uselist=False, cascade="all, delete-orphan")

# settings 테이블
class Settings(Base):
    __tablename__ = "settings"

    session_id = Column(String(36), ForeignKey("game_session.id", ondelete="CASCADE"), primary_key=True, unique=True)
    master_volume = Column(Float, default=1.0)
    bgm_volume = Column(Float, default=1.0)
    sfx_volume = Column(Float, default=1.0)
    is_muted = Column(Boolean, default=False)
    is_windowed = Column(Boolean, default=False)
    resolution_op = Column(String(20), default="1920x1080")
    mic_device = Column(String(200), default="")  # 추가: SettingsMenu.cs 마이크 선택 저장

    session = relationship("GameSession", back_populates="settings")  # ← 이 줄 추가


# save_data 테이블
class SaveData(Base):
    __tablename__ = "save_data"

    session_id = Column(String(36), ForeignKey("game_session.id", ondelete="CASCADE"), primary_key=True, unique=True)
    character_skin = Column(String(100), nullable=False)
    wand_skin = Column(String(100), nullable=False)
    cur_stage = Column(Integer, default=1)
    voice_score = Column(Integer, default=0)
    play_score = Column(Integer, default=0)
    unlocked_spells = Column(JSON, default=list)
    unlocked_skins = Column(JSON, default=list)
    monster_kills = Column(Integer, default=0)
    # 필요할 때만 주석 해제 (이어하기 체력·보스 클리어 여부 기록용)
    # current_hp = Column(Float, default=100.0)
    # boss_defeated = Column(Boolean, default=False)

    session = relationship("GameSession", back_populates="save_data")


# Spell 테이블
class Spell(Base):
    __tablename__ = "spells"

    spell_id = Column(String(50), primary_key=True)           # 예: "fireball"
    spell_name = Column(String(100), nullable=False)          # UI 표시명 (SkillData.skillName)
    category = Column(String(20), nullable=False, default="Normal")  # Normal | Fire | Nature | Water
    voice_command = Column(String(100), nullable=False)       # 대표 주문 (SkillData.voiceCommand)
    voice_aliases = Column(JSON, default=list)                # 오인식·동의어 목록 (예: ["파이어 볼", "화염구"])
    damage = Column(Integer, default=0)                       # 공격력 (SkillData.freeText / DMG 표시)
    cooldown = Column(Float, default=0.35)                    # 쿨타임
    icon_key = Column(String(100), nullable=True)             # Unity Sprite 매핑 키
    projectile_key = Column(String(100), nullable=True)       # 발사 이펙트 프리팹 키
    unlock_stage = Column(Integer, default=1)
    required_score = Column(Integer, default=0)


class Skin(Base):
    __tablename__ = "skins"

    skin_id = Column(String(50), primary_key=True)
    skin_name = Column(String(100), nullable=True)            # SkinSchema와 일치
    skin_type = Column(String(20), nullable=True)             # "character" | "wand